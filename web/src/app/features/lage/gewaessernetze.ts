import { Injectable, inject, signal } from '@angular/core';
import { Api } from '../../core/api/generiert/api';
import { geraeteergebnisseMelden } from '../../core/api/generiert/fn/geodaten/geraeteergebnisse-melden';
import { gewaessernetzAbfragen } from '../../core/api/generiert/fn/geodaten/gewaessernetz-abfragen';
import { gewaessernetzMelden } from '../../core/api/generiert/fn/geodaten/gewaessernetz-melden';
import { GewaessernetzDto } from '../../core/api/generiert/models/gewaessernetz-dto';
import { AusschnittAnfrage } from '../../core/api/generiert/models/ausschnitt-anfrage';
import { GewaesserwegDto } from '../../core/api/generiert/models/gewaesserweg-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { LL, Netz, Netzstand, netzAus, netzRadius, quellenSchluessel } from './geo';

type Eintrag =
  | { art: 'laedt'; radius: number; alt?: Netz }
  | { art: 'netz'; netz: Netz }
  | { art: 'fehler'; radius: number; fehler: string; wieder: number };

/** Overpass-Antwort (nur die Felder, die das Netz braucht). */
interface OverpassAntwort {
  elements?: {
    type: string;
    id: number;
    nodes?: number[];
    geometry?: { lat: number; lon: number }[];
    tags?: Record<string, string>;
  }[];
}

/**
 * Gewässernetze je PLS (SG-10): zuerst über den Server (PostGIS, PostGIS-API, Overpass, Cache), sonst direkt vom Gerät bei
 * den Overpass-Servern der Antwort «Ausstehend»; das Ergebnis geht für alle an den Server zurück, die Versuche in die Statistik.
 * Der Radius wird aufgerundet, damit alle Geräte eines Einsatzes dieselbe Abfrage stellen.
 */
@Injectable()
export class Gewaessernetze {
  private readonly api = inject(Api);
  private readonly netze = new Map<string, Eintrag>();
  /** Zählt geladene Netze hoch; die Karte rechnet dann neu. */
  readonly version = signal(0);
  /** Andere Abfrage um einen PLS, z. B. die öffentliche Ansicht (OE-02); ohne Meldungen an den Server. */
  abfrage?: (p: { radius: number; breite: number; laenge: number }) => Promise<GewaessernetzDto>;

  /** Stand des Netzes für einen PLS; lädt nach, wenn es fehlt oder zu klein ist (weiter = Radius für die ETA). */
  stand(q: LL, drift: number, weiter = 0): Netzstand {
    const k = quellenSchluessel(q);
    const e = this.netze.get(k);
    const radius = netzRadius(drift, weiter);
    if (e?.art === 'laedt') {
      return e.alt ?? 'laedt';
    }
    if (e?.art === 'fehler' && Date.now() < e.wieder) {
      return { fehler: e.fehler };
    }
    if (e?.art === 'netz' && (e.netz.radius >= radius || e.netz.radius >= 30_000)) {
      return e.netz;
    }
    const alt = e?.art === 'netz' ? e.netz : undefined;
    this.netze.set(k, { art: 'laedt', radius, alt });
    void this.laden(q, radius).then(
      (n) => this.fertig(k, { art: 'netz', netz: n }),
      (f: unknown) =>
        this.fertig(k, {
          art: 'fehler',
          radius,
          fehler: schluessel(f),
          wieder: Date.now() + 20_000,
        }),
    );
    return alt ?? 'laedt';
  }

  /** Netz eines Rechtecks (Flussdistanz zwischen zwei Punkten). */
  async rechteck(sued: number, west: number, nord: number, ost: number): Promise<Netz> {
    const r = await this.api.invoke(gewaessernetzAbfragen, { sued, west, nord, ost });
    const wege =
      r.stand === 'Ausstehend' ? await this.direkt(r, { sued, west, nord, ost }) : r.wege;
    return netzAus(zahlen(wege), 0);
  }

  private fertig(k: string, e: Eintrag): void {
    this.netze.set(k, e);
    this.version.update((v) => v + 1);
  }

  private async laden(q: LL, radius: number): Promise<Netz> {
    const params = { radius, breite: +q.lat.toFixed(6), laenge: +q.lon.toFixed(6) };
    const r = this.abfrage
      ? await this.abfrage(params)
      : await this.api.invoke(gewaessernetzAbfragen, params);
    const wege = r.stand === 'Ausstehend' ? await this.direkt(r, params) : r.wege;
    return netzAus(zahlen(wege), radius);
  }

  /** Rückfall: das Gerät fragt die Overpass-Server selbst (andere IP-Adresse) und meldet das Ergebnis dem Server. */
  private async direkt(
    r: GewaessernetzDto,
    a: Partial<AusschnittAnfrage>,
  ): Promise<GewaesserwegDto[]> {
    const ausschnitt: AusschnittAnfrage = {
      radius: null,
      breite: null,
      laenge: null,
      sued: null,
      west: null,
      nord: null,
      ost: null,
      ...a,
    };
    if (!r.abfrage || !r.server.length) {
      throw new Error('fehler.geodaten.nicht_verfuegbar');
    }
    const ergebnisse: { adresse: string; ok: boolean; ms: number; fehler: string | null }[] = [];
    const melden = () => {
      if (ergebnisse.length && !this.abfrage) {
        void this.api
          .invoke(geraeteergebnisseMelden, { body: { ergebnisse } })
          .catch(() => undefined);
      }
    };
    for (const adresse of r.server) {
      const t = Date.now();
      const ac = new AbortController();
      const zeit = setTimeout(() => ac.abort(), 30_000);
      try {
        const res = await fetch(adresse, {
          method: 'POST',
          body: new URLSearchParams({ data: r.abfrage }),
          signal: ac.signal,
        });
        if (!res.ok) {
          ergebnisse.push({ adresse, ok: false, ms: Date.now() - t, fehler: 'HTTP ' + res.status });
          continue;
        }
        const j = (await res.json()) as OverpassAntwort;
        if (!j.elements) {
          ergebnisse.push({ adresse, ok: false, ms: Date.now() - t, fehler: 'Ungültige Antwort' });
          continue;
        }
        ergebnisse.push({ adresse, ok: true, ms: Date.now() - t, fehler: null });
        melden();
        const wege: GewaesserwegDto[] = j.elements
          .filter(
            (e) =>
              e.type === 'way' && e.nodes && e.geometry && e.nodes.length === e.geometry.length,
          )
          .map((e) => ({
            id: e.id,
            knoten: e.nodes!,
            punkte: e.geometry!.map((g) => [g.lat, g.lon]),
            art: e.tags?.['waterway'] ?? 'river',
            name: e.tags?.['name'] ?? null,
          }));
        if (!this.abfrage) {
          void this.api
            .invoke(gewaessernetzMelden, { body: { ausschnitt, wege } })
            .catch(() => undefined);
        }
        return wege;
      } catch (f) {
        const abbruch = f instanceof DOMException && f.name === 'AbortError';
        ergebnisse.push({
          adresse,
          ok: false,
          ms: Date.now() - t,
          fehler: abbruch ? 'Zeitüberschreitung' : 'Keine Antwort',
        });
      } finally {
        clearTimeout(zeit);
      }
    }
    melden();
    throw new Error('fehler.geodaten.nicht_verfuegbar');
  }
}

const zahlen = (wege: GewaesserwegDto[]) =>
  wege.map((w) => ({
    id: Number(w.id),
    knoten: w.knoten.map(Number),
    punkte: w.punkte.map((p) => p.map(Number)),
  }));

/** Übersetzungsschlüssel eines Fehlers beim Laden. */
export const schluessel = (f: unknown) =>
  f instanceof Error && f.message.startsWith('fehler.') ? f.message : fehlerSchluessel(f);
