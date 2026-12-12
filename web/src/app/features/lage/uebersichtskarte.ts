import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  effect,
  inject,
  resource,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import * as L from 'leaflet';
import { Api } from '../../core/api/generiert/api';
import { festeStandorteAbfragen } from '../../core/api/generiert/fn/lage/feste-standorte-abfragen';
import { lageeinstellungenAbfragen } from '../../core/api/generiert/fn/lage/lageeinstellungen-abfragen';
import { FesterStandortDto } from '../../core/api/generiert/models/fester-standort-dto';
import { NavigationspunktDto } from '../../core/api/generiert/models/navigationspunkt-dto';
import { StandortkategorieDto } from '../../core/api/generiert/models/standortkategorie-dto';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { LL, distanz, navigationsLink } from './geo';
import { esc, farbeOk, grundkarte } from './grundkarte';

const AUS = 'sw_fest_aus';
const ZU = 'sw_fest_zu';
/** KA-10: so lange folgt die Startansicht einem spät eintreffenden eigenen Standort. */
export const NACHFUEHREN_MS = 20_000;

function gemerkt(k: string): Set<string> {
  try {
    const w: unknown = JSON.parse(localStorage.getItem(k) ?? '[]');
    return new Set(Array.isArray(w) ? w.filter((x): x is string => typeof x === 'string') : []);
  } catch {
    return new Set();
  }
}

function merken(k: string, s: Set<string>): void {
  try {
    localStorage.setItem(k, JSON.stringify([...s]));
  } catch {
    /* Speicher voll oder gesperrt: Wahl gilt nur bis zum Neuladen */
  }
}

export interface Kategoriegruppe {
  id: string;
  name: string;
  standorte: FesterStandortDto[];
}

/** MB-05: aktive Standorte nach Kategorie in der Reihenfolge der Verwaltung, ohne Kategorie zuletzt. */
export function nachKategorie(
  standorte: FesterStandortDto[],
  kategorien: StandortkategorieDto[],
  ohne: string,
): Kategoriegruppe[] {
  const sortiert = [...kategorien].sort((a, b) => Number(a.sortierung) - Number(b.sortierung));
  const gruppen: Kategoriegruppe[] = sortiert.map((k) => ({
    id: k.id,
    name: k.name,
    standorte: standorte.filter((s) => s.aktiv && s.kategorieId === k.id),
  }));
  const bekannt = new Set(kategorien.map((k) => k.id));
  gruppen.push({
    id: '',
    name: ohne,
    standorte: standorte.filter((s) => s.aktiv && (!s.kategorieId || !bekannt.has(s.kategorieId))),
  });
  return gruppen
    .filter((g) => g.standorte.length)
    .map((g) => ({
      ...g,
      standorte: [...g.standorte].sort(
        (a, b) =>
          Number(a.sortierung ?? 999) - Number(b.sortierung ?? 999) || a.name.localeCompare(b.name),
      ),
    }));
}

/**
 * MB-15: Ziele für 🧭. Ohne Navigationspunkt der Standort selbst, sonst die Punkte nach Luftlinie vom eigenen
 * Standort (ohne eigenen Standort in der Reihenfolge der Verwaltung).
 */
export function naviZiele(
  s: FesterStandortDto,
  ich: LL | null,
): { notiz: string | null; ziel: LL; meter: number | null }[] {
  const punkte: NavigationspunktDto[] = s.navigation ?? [];
  const ziele = punkte.length
    ? punkte.map((p) => ({
        notiz: p.notiz,
        ziel: { lat: Number(p.breite), lon: Number(p.laenge) },
      }))
    : [{ notiz: null, ziel: { lat: Number(s.breite), lon: Number(s.laenge) } }];
  const mit = ziele.map((z) => ({ ...z, meter: ich ? Math.round(distanz(ich, z.ziel)) : null }));
  return ich ? mit.sort((a, b) => a.meter! - b.meter!) : mit;
}

/** Karte ohne laufenden Einsatz (KA-10, MB-05, MB-15): eigener Standort und feste Standorte mit Liste. */
@Component({
  selector: 'sw-uebersichtskarte',
  imports: [TranslocoDirective, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flaeche" *transloco="let t">
      <div #karte class="karte" data-test="uebersichtskarte"></div>
      <a class="fab zurueck" routerLink="../einsaetze" [title]="t('karte.zurueck')">←</a>
      <button
        type="button"
        class="fab liste"
        data-test="feste-knopf"
        [class.an]="offen()"
        [title]="t('karte.feste_standorte')"
        (click)="offen.set(!offen())"
      >
        📍 <span class="zahl">{{ anzahl() }}</span>
      </button>
      @if (ich()) {
        <button
          type="button"
          class="fab mich"
          [title]="t('karte.mein_standort')"
          (click)="zeigen(ich()!)"
        >
          ◎
        </button>
      }
      @if (offen()) {
        <aside class="fenster" data-test="feste-liste">
          <header>
            <strong>{{ t('karte.feste_standorte') }}</strong>
            <button type="button" class="leise" (click)="offen.set(false)">✕</button>
          </header>
          @if (fehler()) {
            <p class="hinweis">{{ t('karte.laden_fehler') }}</p>
          }
          @for (g of gruppen(); track g.id) {
            <details [open]="!zu().has(g.id)" (toggle)="zuklappen(g.id, $event)">
              <summary>
                <input
                  type="checkbox"
                  [checked]="gruppeSichtbar(g)"
                  (click)="$event.stopPropagation()"
                  (change)="gruppeUmschalten(g)"
                />
                <span translate="no">{{ g.name }}</span> ({{ g.standorte.length }})
              </summary>
              <ul>
                @for (s of g.standorte; track s.id) {
                  <li>
                    <label>
                      <input
                        type="checkbox"
                        [checked]="!aus().has(s.id)"
                        (change)="umschalten(s.id)"
                      />
                      <span translate="no">{{ s.name }}</span>
                    </label>
                    <span class="knoepfe">
                      <button type="button" (click)="standortZeigen(s)">
                        {{ t('einsatz.zeigen') }}
                      </button>
                      <button
                        type="button"
                        [title]="t('karte.navigation')"
                        (click)="navi.set(navi() === s.id ? null : s.id)"
                      >
                        🧭
                      </button>
                    </span>
                    @if (navi() === s.id) {
                      <ul class="ziele" data-test="navi-ziele">
                        @for (z of ziele(s); track $index) {
                          <li>
                            <a [href]="link(z.ziel)" target="_blank" rel="noopener">
                              <span translate="no">{{ z.notiz || s.name }}</span>
                              @if (z.meter !== null) {
                                <small>({{ km(z.meter) }})</small>
                              }
                            </a>
                          </li>
                        }
                      </ul>
                    }
                  </li>
                }
              </ul>
            </details>
          } @empty {
            <p class="hinweis">{{ t('karte.keine_standorte') }}</p>
          }
        </aside>
      }
    </div>
  `,
  styles: `
    .flaeche {
      position: fixed;
      inset: 0;
      z-index: 5;
    }
    .karte {
      position: absolute;
      inset: 0;
    }
    .fab {
      position: absolute;
      z-index: 1000;
      min-width: 2.75rem;
      height: 2.75rem;
      border-radius: 1.4rem;
      border: none;
      background: var(--sw-flaeche, #fff);
      box-shadow: 0 1px 4px #0006;
      display: grid;
      place-items: center;
      text-decoration: none;
      color: inherit;
      padding: 0 0.6rem;
    }
    .fab.an {
      outline: 2px solid var(--sw-akzent, #1f6fd1);
    }
    .zurueck {
      top: 0.75rem;
      left: 0.75rem;
    }
    .liste {
      right: 0.75rem;
      bottom: 7rem;
    }
    .mich {
      right: 0.75rem;
      bottom: 10.5rem;
    }
    .zahl {
      font-size: 0.8rem;
    }
    .fenster {
      position: absolute;
      z-index: 1001;
      top: 0;
      right: 0;
      bottom: 0;
      width: min(24rem, 100%);
      overflow: auto;
      background: var(--sw-flaeche, #fff);
      box-shadow: -2px 0 8px #0004;
      padding: 0.75rem;
    }
    header {
      display: flex;
      justify-content: space-between;
      align-items: center;
    }
    ul {
      list-style: none;
      padding-left: 0.5rem;
    }
    li {
      margin: 0.3rem 0;
    }
    .knoepfe {
      display: inline-flex;
      gap: 0.25rem;
      margin-left: 0.5rem;
    }
    .ziele small {
      margin-left: 0.3rem;
    }
  `,
})
export class Uebersichtskarte {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly element = viewChild.required<ElementRef<HTMLElement>>('karte');

  protected readonly offen = signal(false);
  protected readonly aus = signal(gemerkt(AUS));
  protected readonly zu = signal(gemerkt(ZU));
  protected readonly navi = signal<string | null>(null);
  protected readonly ich = signal<LL | null>(null);
  private readonly karte = signal<L.Map | null>(null);
  private readonly ebene = L.layerGroup();
  private grund: L.Layer | null = null;
  /** KA-10: nachführen, bis die Person die Karte selbst bewegt oder die Frist abläuft. */
  private nachfuehren = true;
  private readonly start = Date.now();

  private readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(festeStandorteAbfragen, { mandant }),
  });
  private readonly einstellungen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(lageeinstellungenAbfragen, { mandant }),
  });
  protected readonly fehler = computed(() => !!this.daten.error());
  protected readonly gruppen = computed(() => {
    const d = this.daten.value();
    return d ? nachKategorie(d.standorte, d.kategorien, '–') : [];
  });
  protected readonly anzahl = computed(() =>
    this.gruppen().reduce((n, g) => n + g.standorte.filter((s) => !this.aus().has(s.id)).length, 0),
  );
  private readonly navApp = computed(() => {
    const e = this.einstellungen.value();
    return e?.navigationStandard || e?.navigationsApps[0] || 'google';
  });

  constructor() {
    afterNextRender(() => this.karteAnlegen());
    effect(() => this.grundkarteZeigen());
    effect(() => this.zeichnen());
    const destroy = inject(DestroyRef);
    if (typeof navigator !== 'undefined' && navigator.geolocation) {
      const id = navigator.geolocation.watchPosition(
        (p) => this.ich.set({ lat: p.coords.latitude, lon: p.coords.longitude }),
        () => undefined,
        { enableHighAccuracy: true, maximumAge: 30_000 },
      );
      destroy.onDestroy(() => navigator.geolocation.clearWatch(id));
    }
    destroy.onDestroy(() => this.karte()?.remove());
  }

  private karteAnlegen(): void {
    const m = L.map(this.element().nativeElement, { zoomControl: false }).setView([46.8, 8.2], 8);
    L.control.zoom({ position: 'bottomright' }).addTo(m);
    L.control.scale({ imperial: false, position: 'bottomleft' }).addTo(m);
    this.ebene.addTo(m);
    // Nur Bewegungen der Person beenden das Nachführen (KA-10), nicht fitBounds selbst.
    const halt = () => (this.nachfuehren = false);
    m.on('dragstart', halt);
    m.on('dblclick', halt);
    m.getContainer().addEventListener('wheel', halt, { passive: true });
    this.karte.set(m);
  }

  private grundkarteZeigen(): void {
    const m = this.karte();
    const e = this.einstellungen.value();
    if (!m || !e?.karten.length || this.grund) {
      return;
    }
    let wahl = '';
    try {
      wahl = localStorage.getItem('sw_grundkarte') ?? '';
    } catch {
      /* ohne Speicher gilt der Standard */
    }
    const k =
      e.karten.find((x) => x.schluessel === wahl) ??
      e.karten.find((x) => x.schluessel === e.standardKarte) ??
      e.karten[0];
    this.grund = grundkarte(k).addTo(m);
  }

  private zeichnen(): void {
    const m = this.karte();
    const aus = this.aus();
    const ich = this.ich();
    this.ebene.clearLayers();
    if (!m) {
      return;
    }
    const sichtbar = this.gruppen().flatMap((g) => g.standorte.filter((s) => !aus.has(s.id)));
    const punkte: L.LatLngExpression[] = [];
    for (const s of sichtbar) {
      const farbe = farbeOk(s.farbe, '#7048e8');
      const ll: L.LatLngTuple = [Number(s.breite), Number(s.laenge)];
      const titel = `<strong>${esc(s.name)}</strong>${s.beschreibung ? `<br>${esc(s.beschreibung)}` : ''}`;
      if (s.form !== 'Punkt' && s.punkte.length > 1) {
        const pts = s.punkte.map((p) => [Number(p[0]), Number(p[1])] as L.LatLngTuple);
        (s.form === 'Bereich'
          ? L.polygon(pts, { color: farbe, weight: 2 })
          : L.polyline(pts, { color: farbe, weight: 3 })
        )
          .bindPopup(titel)
          .addTo(this.ebene);
        punkte.push(...pts);
      } else {
        L.circleMarker(ll, {
          radius: 8,
          color: '#fff',
          weight: 2,
          fillColor: farbe,
          fillOpacity: 1,
        })
          .bindTooltip(esc(s.kuerzel || s.name))
          .bindPopup(titel)
          .addTo(this.ebene);
        punkte.push(ll);
      }
    }
    if (ich) {
      L.circleMarker([ich.lat, ich.lon], {
        radius: 7,
        color: '#fff',
        weight: 2,
        fillColor: '#1f6fd1',
        fillOpacity: 1,
      }).addTo(this.ebene);
      punkte.push([ich.lat, ich.lon]);
    }
    // KA-10: Startansicht mit eigenem Standort und allen eingeblendeten festen Standorten, in den ersten 20 s nachgeführt.
    if (this.nachfuehren && Date.now() - this.start < NACHFUEHREN_MS && punkte.length) {
      if (punkte.length === 1) {
        m.setView(punkte[0], 14);
      } else {
        m.fitBounds(L.latLngBounds(punkte), { padding: [40, 40], maxZoom: 15 });
      }
    }
  }

  protected zeigen(p: LL): void {
    this.nachfuehren = false;
    this.karte()?.setView([p.lat, p.lon], Math.max(this.karte()!.getZoom(), 15));
  }

  protected standortZeigen(s: FesterStandortDto): void {
    this.zeigen({ lat: Number(s.breite), lon: Number(s.laenge) });
    if (window.matchMedia?.('(max-width: 40rem)').matches) {
      this.offen.set(false);
    }
  }

  protected ziele(s: FesterStandortDto) {
    return naviZiele(s, this.ich());
  }

  protected link(p: LL): string {
    return navigationsLink(this.navApp(), p);
  }

  protected km(m: number): string {
    return m < 1000 ? `${m} m` : `${(m / 1000).toFixed(1)} km`;
  }

  protected umschalten(id: string): void {
    const s = new Set(this.aus());
    if (s.has(id)) {
      s.delete(id);
    } else {
      s.add(id);
    }
    this.aus.set(s);
    merken(AUS, s);
  }

  protected gruppeSichtbar(g: Kategoriegruppe): boolean {
    return g.standorte.some((s) => !this.aus().has(s.id));
  }

  protected gruppeUmschalten(g: Kategoriegruppe): void {
    const s = new Set(this.aus());
    const zeigen = !this.gruppeSichtbar(g);
    for (const x of g.standorte) {
      if (zeigen) {
        s.delete(x.id);
      } else {
        s.add(x.id);
      }
    }
    this.aus.set(s);
    merken(AUS, s);
  }

  protected zuklappen(id: string, e: Event): void {
    const offen = (e.target as HTMLDetailsElement).open;
    const s = new Set(this.zu());
    if (offen) {
      s.delete(id);
    } else {
      s.add(id);
    }
    this.zu.set(s);
    merken(ZU, s);
  }
}
