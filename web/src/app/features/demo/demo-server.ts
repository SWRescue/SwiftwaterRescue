import { EinsatzDto } from '../../core/api/generiert/models/einsatz-dto';
import { EinsatzKurzDto } from '../../core/api/generiert/models/einsatz-kurz-dto';
import { EinsatzLageDto } from '../../core/api/generiert/models/einsatz-lage-dto';
import { EinsatzkraftDto } from '../../core/api/generiert/models/einsatzkraft-dto';
import { EinsatzlogDto } from '../../core/api/generiert/models/einsatzlog-dto';
import { EinsatztypKurzDto } from '../../core/api/generiert/models/einsatztyp-kurz-dto';
import { ExterneDto } from '../../core/api/generiert/models/externe-dto';
import { HelikopterDto } from '../../core/api/generiert/models/helikopter-dto';
import { FahrzeugeDto } from '../../core/api/generiert/models/fahrzeuge-dto';
import { FesteStandorteDto } from '../../core/api/generiert/models/feste-standorte-dto';
import { LagebildDto } from '../../core/api/generiert/models/lagebild-dto';
import { MarkierungDto } from '../../core/api/generiert/models/markierung-dto';
import { NachrichtDto } from '../../core/api/generiert/models/nachricht-dto';
import { PlsDto } from '../../core/api/generiert/models/pls-dto';
import { RettlingDto } from '../../core/api/generiert/models/rettling-dto';
import { RettlingPlsDto } from '../../core/api/generiert/models/rettling-pls-dto';
import { SicherheitsstandDto } from '../../core/api/generiert/models/sicherheitsstand-dto';
import { DemoAntwort } from '../../core/demo/demo-modus';
import { LL, distanz } from '../lage/geo';
import {
  BEISPIEL,
  DEMO_FUNKTIONEN,
  KARTEN,
  OPTIONEN,
  PERSONEN,
  ROLLEN,
  TYP_ID,
  TYP_UEBUNG_ID,
  standorte,
  DEMO_STATUS,
} from './demo-daten';

/** Ein Einsatz im Demo mit allem, was die Einsatz-App abfragt. */
interface DemoEinsatz {
  einsatz: EinsatzDto;
  kraefte: EinsatzkraftDto[];
  externe: ExterneDto[];
  rettlinge: RettlingDto[];
  nachrichten: NachrichtDto[];
  log: EinsatzlogDto[];
  gelesenBis: string | null;
  pls: PlsDto | null;
  rettlingPls: RettlingPlsDto[];
  markierungen: MarkierungDto[];
  fliess: number | null;
  sperren: boolean;
  /** Ziele der simulierten Einsatzkräfte. */
  ziele: Record<string, LL>;
  /** Sekunden seit dem Start des Einsatzes, in denen die Simulation lief. */
  takt: number;
  /** Erledigte Schritte der Simulation. */
  schritte: string[];
  /** Antworten auf eigene Nachrichten: fällig ab Takt. */
  antworten: { takt: number; text: string }[];
  beispiel: boolean;
  /** Notrufe (SO-07); fehlt in älteren gespeicherten Ständen. */
  notrufe?: DemoNotruf[];
}

/** Notruf im Demo (SO-07). */
interface DemoNotruf {
  id: string;
  kontoId: string;
  ausgeloest: string;
  /** Takt beim Auslösen: die simulierte Einsatzleitung quittiert zwei Schritte später. */
  takt: number;
  quittiert: string | null;
  quittiertVon: string | null;
}

/** Gespeicherter Stand des Demos (sessionStorage, DM-03). */
export interface DemoStand {
  version: 1;
  beispiel: boolean;
  simulation: boolean;
  /** Rechte der Einsatzleitung (DM-06): alle Funktionen oder gewöhnliche Einsatzkraft. */
  leitung: boolean;
  ich: { id: string; name: string };
  zaehler: number;
  einsaetze: DemoEinsatz[];
  standorte: FesteStandorteDto;
  /** Einsatztypen der Organisation als Vorgaben (DM-08); leer = Demo-Typen. */
  typen?: EinsatztypKurzDto[];
}

/** Vorgaben der Organisation für ein Demo «ohne Daten» (DM-08), nur gelesen beim Start. */
export interface DemoVorgaben {
  standorte: FesteStandorteDto | null;
  typen: EinsatztypKurzDto[];
}

/** Übernimmt die Vorgaben der Organisation in einen leeren Stand (DM-08). */
export function vorgabenUebernehmen(s: DemoStand, v: DemoVorgaben): DemoStand {
  if (s.beispiel) {
    return s;
  }
  if (v.standorte) {
    s.standorte = v.standorte;
  }
  s.typen = v.typen.map((t) => ({ ...t, funktionen: DEMO_FUNKTIONEN }));
  return s;
}

/** Ein Schritt der Simulation dauert so viele Sekunden. */
export const TAKT_S = 3;
const FUSS_MS = 1.4;
const AUTO_MS = 12;

const iso = (ms: number) => new Date(ms).toISOString();
const ok = (body: unknown = ''): DemoAntwort => ({ status: 200, body });
const fehler = (status: number, code: string): DemoAntwort => ({ status, body: { code } });

/** Neuer Stand; mit Beispieldaten läuft ein Einsatz an der Reuss in Luzern (DM-04). */
export function neuerStand(
  beispiel: boolean,
  ich: { id: string; name: string },
  jetzt = Date.now(),
): DemoStand {
  const s: DemoStand = {
    version: 1,
    beispiel,
    simulation: true,
    leitung: true,
    ich,
    zaehler: 1,
    einsaetze: [],
    standorte: standorte(beispiel),
  };
  if (beispiel) {
    const e = einsatzAnlegen(s, TYP_ID, BEISPIEL.meldung, PERSONEN[0], jetzt - 4 * 60_000, true);
    const beat = kraftAnlegen(e, PERSONEN[0], 'demo-opt-leitung', BEISPIEL.depot, jetzt - 230_000);
    beat.spezialrolleId = 'demo-rolle-el';
    beat.leitung = true;
    const carla = kraftAnlegen(
      e,
      PERSONEN[1],
      'demo-opt-ort',
      { lat: 47.0512, lon: 8.3021 },
      jetzt - 200_000,
    );
    carla.spezialrolleId = 'demo-rolle-wasser';
    e.ziele[carla.kontoId] = BEISPIEL.ufer;
    e.pls = {
      breite: BEISPIEL.pls.lat,
      laenge: BEISPIEL.pls.lon,
      zeit: iso(jetzt - 4 * 60_000),
      alarmzeit: true,
    };
    loggen(
      e,
      beat.kontoId,
      'pls',
      { zeit: new Date(jetzt - 4 * 60_000).toLocaleTimeString('de-CH') },
      jetzt - 220_000,
    );
    e.fliess = BEISPIEL.fliess;
    loggen(e, beat.kontoId, 'fliess', { ms: String(BEISPIEL.fliess) }, jetzt - 210_000);
    e.rettlinge.push({
      id: id(s, 'r'),
      nummer: 1,
      name: null,
      beschreibung: 'Rote Jacke, ca. 30 Jahre',
      stand: 'Vermisst',
      breite: null,
      laenge: null,
      gerettet: null,
    });
    loggen(e, beat.kontoId, 'rettling_neu', { nummer: '1', name: '' }, jetzt - 205_000);
    e.externe.push({
      id: id(s, 'x'),
      name: 'Polizei Luzern',
      kuerzel: 'POL',
      farbe: '#2c3e50',
      beschreibung: 'Patrouille vor Ort',
      breite: 47.0531,
      laenge: 8.3055,
      spezialrolleId: null,
    });
    loggen(e, beat.kontoId, 'extern_neu', { name: 'Polizei Luzern' }, jetzt - 200_000);
    markierung(
      s,
      e,
      beat.kontoId,
      'Treffpunkt',
      'Punkt',
      [[47.0521, 8.3069]],
      '#e67e22',
      jetzt - 190_000,
    );
  }
  return s;
}

function id(s: DemoStand, art: string): string {
  return `demo-${art}-${s.zaehler++}`;
}

function einsatzAnlegen(
  s: DemoStand,
  typ: string,
  meldung: string,
  von: { id: string; name: string },
  zeit: number,
  beispiel: boolean,
): DemoEinsatz {
  const uebung = typ === TYP_UEBUNG_ID;
  const e: DemoEinsatz = {
    einsatz: {
      id: id(s, 'e'),
      einsatztypId: typ,
      typname: uebung ? 'Übung (Demo)' : 'Wasserrettung (Demo)',
      typfarbe: uebung ? '#8e44ad' : '#1f6fd1',
      kategorie: uebung ? 'Sekundaer' : 'Primaer',
      meldung,
      alarmzeit: iso(zeit),
      gestartet: iso(zeit),
      gestartetVon: von.id,
      gestartetVonName: von.name,
      beendet: null,
      alleAufgeboten: true,
      beitrittFuerAlle: true,
      bezugId: null,
      aufzeichnung: 'Aus',
      gruppen: [],
      personen: [],
    },
    kraefte: [],
    externe: [],
    rettlinge: [],
    nachrichten: [],
    log: [],
    gelesenBis: null,
    pls: null,
    rettlingPls: [],
    markierungen: [],
    fliess: null,
    sperren: true,
    ziele: {},
    takt: 0,
    schritte: [],
    antworten: [],
    beispiel,
  };
  s.einsaetze.unshift(e);
  loggen(e, von.id, 'start', { meldung }, zeit);
  return e;
}

function kraftAnlegen(
  e: DemoEinsatz,
  p: { id: string; name: string },
  option: string,
  ort: LL | null,
  zeit = Date.now(),
): EinsatzkraftDto {
  const k: EinsatzkraftDto = {
    kontoId: p.id,
    name: p.name,
    einrueckoptionId: option,
    angenommen: iso(zeit),
    leitung: OPTIONEN.find((o) => o.id === option)?.leitungsrechte ?? false,
    spezialrolleId: null,
    breite: ort?.lat ?? null,
    laenge: ort?.lon ?? null,
    standortZeit: ort ? iso(zeit) : null,
    status: ort ? 'site' : 'nopos',
    statusSeit: iso(zeit),
    ziel: { art: 'pls', id: null, name: null, breite: null, laenge: null, folgeziel: null },
    eta: null,
    etaQuelle: null,
  };
  e.kraefte.push(k);
  loggen(e, p.id, 'annahme', { option: OPTIONEN.find((o) => o.id === option)?.name ?? '' }, zeit);
  return k;
}

function loggen(
  e: DemoEinsatz,
  kontoId: string | null,
  art: string,
  daten: Record<string, string>,
  zeit = Date.now(),
): void {
  e.log.push({ id: e.log.length + 1, art, daten, kontoId, person: null, zeit: iso(zeit) });
}

function markierung(
  s: DemoStand,
  e: DemoEinsatz,
  von: string,
  name: string,
  form: 'Punkt' | 'Linie' | 'Bereich',
  punkte: number[][],
  farbe: string,
  zeit = Date.now(),
): void {
  e.markierungen.push({
    id: id(s, 'm'),
    name,
    form,
    punkte,
    farbe,
    symbol: null,
    erstellt: iso(zeit),
    erstelltVon: von,
  });
  loggen(
    e,
    von,
    form === 'Punkt' ? 'markierung' : form === 'Linie' ? 'linie' : 'bereich',
    { name, km: '', ha: '' },
    zeit,
  );
}

/** Bewegt einen Punkt höchstens `m` Meter auf das Ziel zu. */
export function schritt(von: LL, ziel: LL, m: number): LL {
  const d = distanz(von, ziel);
  if (d <= m || d === 0) {
    return { ...ziel };
  }
  const f = m / d;
  return { lat: von.lat + (ziel.lat - von.lat) * f, lon: von.lon + (ziel.lon - von.lon) * f };
}

/**
 * Demo-Server im Browser (DM-01, DM-03, DM-05): beantwortet die Abfragen der Einsatz-App aus dem Stand und
 * simuliert die übrigen Einsatzkräfte. Nichts geht an den Server.
 */
export class DemoServer {
  /** Meldung bei einer Nachricht einer simulierten Person (DM-07: «DEMO –»). */
  beiNachricht: ((einsatzId: string, name: string, text: string) => void) | null = null;

  constructor(
    public stand: DemoStand,
    private readonly geaendert: (einsatzId: string | null) => void = () => undefined,
    private readonly jetzt: () => number = Date.now,
  ) {}

  private einsatz(eid: string): DemoEinsatz | undefined {
    return this.stand.einsaetze.find((e) => e.einsatz.id === eid);
  }

  private ich(e: DemoEinsatz): EinsatzkraftDto | undefined {
    return e.kraefte.find((k) => k.kontoId === this.stand.ich.id);
  }

  private leitung(e: DemoEinsatz): boolean {
    const k = this.ich(e);
    return !!k && !e.einsatz.beendet && this.stand.leitung;
  }

  private name(kontoId: string | null): string | null {
    if (!kontoId) {
      return null;
    }
    if (kontoId === this.stand.ich.id) {
      return this.stand.ich.name;
    }
    return PERSONEN.find((p) => p.id === kontoId)?.name ?? null;
  }

  /** Bearbeitet eine Anfrage; `null`, wenn das Demo sie nicht kennt (404 «demo.nicht_verfuegbar»). */
  bearbeiten(methode: string, pfad: string, body: unknown): DemoAntwort | null {
    const [weg, abfrage] = pfad.split('?');
    const t = weg
      .replace(/^\/api\/t\/[^/]+/, '')
      .split('/')
      .filter(Boolean);
    const m = methode.toUpperCase();
    const b = (body ?? {}) as Record<string, unknown>;
    if (weg.startsWith('/api/geodaten/gewaessernetz')) {
      return this.gewaessernetz(m, abfrage ?? '');
    }
    if (weg.startsWith('/api/geodaten/')) {
      return m === 'GET' ? ok([]) : ok();
    }
    if (weg === '/api/konto/rechte') {
      return ok([]);
    }
    const [a, x, c, y, d] = t;
    if (m === 'GET') {
      switch (a) {
        case 'meine-rechte':
          return ok({ kennung: '_demo', name: 'Demo', rechte: [], istSystemadministrator: false });
        case 'personen':
          return ok(
            [...PERSONEN, this.stand.ich].map((p) => ({
              kontoId: p.id,
              name: p.name,
              anmeldename: p.id,
              status: 'Aktiv',
            })),
          );
        case 'gruppen':
        case 'vorlagen-externe':
        case 'planungen':
          return ok([]);
        case 'einstellungen':
          return ok({ applogFristTage: 30, geschwindigkeit: 'kmh', vorgabesprache: 'de' });
        case 'einsatztypen':
          return x ? ok(this.aufgebot()) : ok(this.typen());
        case 'lage':
          return x === 'standorte' ? ok(this.stand.standorte) : null;
        case 'einsaetze':
          if (!x) {
            return ok(this.stand.einsaetze.map((e) => this.kurz(e)));
          }
          return this.lesen(x, c);
      }
      return null;
    }
    if (a === 'suchgebiet-erreicht' && m === 'POST') {
      return ok();
    }
    if (a === 'standort' && m === 'POST') {
      return this.standort(b);
    }
    if (a === 'einsaetze' && !x && m === 'POST') {
      return this.starten(b);
    }
    if (a === 'einsaetze' && x) {
      const e = this.einsatz(x);
      if (!e) {
        return fehler(404, 'einsatz.nicht_gefunden');
      }
      const r = this.schreiben(e, m, c, y, d, b);
      if (r && r.status < 400) {
        this.geaendert(e.einsatz.id);
      }
      return r;
    }
    return null;
  }

  private typen(): EinsatztypKurzDto[] {
    if (this.stand.typen?.length) {
      return this.stand.typen.map((t) => ({ ...t, darfStarten: this.stand.leitung }));
    }
    return [
      {
        id: TYP_ID,
        name: 'Wasserrettung (Demo)',
        farbe: '#1f6fd1',
        kategorie: 'Primaer',
        funktionen: DEMO_FUNKTIONEN,
        darfStarten: this.stand.leitung,
        aufzeichnung: false,
      },
      {
        id: TYP_UEBUNG_ID,
        name: 'Übung (Demo)',
        farbe: '#8e44ad',
        kategorie: 'Sekundaer',
        funktionen: DEMO_FUNKTIONEN,
        darfStarten: this.stand.leitung,
        aufzeichnung: false,
      },
    ];
  }

  private aufgebot() {
    return {
      alleErlaubt: true,
      bezug: 'Kein',
      bezuege: [],
      gruppen: [],
      personen: PERSONEN.map((p) => ({
        kontoId: p.id,
        name: p.name,
        einsatzfaehig: true,
        bis: null,
        grund: null,
      })),
    };
  }

  private kurz(e: DemoEinsatz): EinsatzKurzDto {
    const ich = this.ich(e);
    return {
      id: e.einsatz.id,
      einsatztypId: e.einsatz.einsatztypId,
      typname: e.einsatz.typname,
      typfarbe: e.einsatz.typfarbe,
      kategorie: e.einsatz.kategorie,
      meldung: e.einsatz.meldung,
      alarmzeit: e.einsatz.alarmzeit,
      beendet: e.einsatz.beendet,
      aufgeboten: true,
      teilnehmend: !!ich,
      teilnehmende: e.kraefte.length,
    };
  }

  private lesen(eid: string, was: string | undefined): DemoAntwort | null {
    const e = this.einsatz(eid);
    if (!e) {
      return fehler(404, 'einsatz.nicht_gefunden');
    }
    switch (was) {
      case undefined:
        return ok(this.lage(e));
      case 'lagebild':
        return ok(this.lagebild(e));
      case 'log':
        return ok(this.log(e));
      case 'sicherheit':
        return ok(this.sicherheit(e));
      case 'uebung':
        return ok({
          uebung: false,
          leitung: false,
          elemente: [],
          planungId: null,
          start: null,
          titel: null,
        });
      case 'helikopter':
        return ok(this.helikopter(e));
      case 'fahrzeuge':
        return ok(this.fahrzeuge(e));
      case 'absuche':
        return ok({ abschnitte: [], punkte: [], jetzt: iso(this.jetzt()) });
    }
    return null;
  }

  lage(e: DemoEinsatz): EinsatzLageDto {
    const ich = this.ich(e);
    const leitung = this.leitung(e);
    return {
      einsatz: e.einsatz,
      funktionen: DEMO_FUNKTIONEN,
      einrueckoptionen: OPTIONEN,
      spezialrollen: ROLLEN,
      einsatzkraefte: e.kraefte,
      status: DEMO_STATUS,
      externe: e.externe,
      rettlinge: e.rettlinge,
      nachrichten: e.nachrichten.map((n) => ({
        ...n,
        anMich:
          n.kontoId !== this.stand.ich.id &&
          (!n.empfaenger.length || n.empfaenger.includes(this.stand.ich.id)),
      })),
      ich: {
        teilnehmend: !!ich,
        leitung,
        einrueckoptionId: ich?.einrueckoptionId ?? null,
        spezialrolleId: ich?.spezialrolleId ?? null,
        nachrichtenLesen: true,
        nachrichtenSenden: !!ich,
        gelesenBis: e.gelesenBis,
        andererEinsatzId: null,
        kontoId: this.stand.ich.id,
      },
    };
  }

  lagebild(e: DemoEinsatz): LagebildDto {
    return {
      einsatzId: e.einsatz.id,
      pls: e.pls,
      rettlingPls: e.rettlingPls,
      markierungen: e.markierungen,
      fliessgeschwindigkeit: e.fliess,
      fliessQuelle: null,
      flusssperren: { an: e.sperren, aus: [] },
      absuche: null,
      einstellungen: {
        karten: KARTEN,
        standardKarte: KARTEN[0].schluessel,
        koordinatensystem: 'lv95',
        navigationStandard: 'google',
        navigationsApps: ['google', 'apple'],
        objektartenImEinsatz: [],
        ohneSymbol: false,
        standortNaeheKm: 5,
        symbole: [],
        vergleichsgeschwindigkeiten: [1, 2, 3],
      },
    };
  }

  /** Rettungshelikopter kreist im Beispiel über dem PLS (DM-05), eine Runde je zwei Minuten. */
  helikopter(e: DemoEinsatz): HelikopterDto {
    const aus: HelikopterDto = {
      an: false,
      sichtbar: true,
      schaltbar: false,
      erreichbar: true,
      intervallS: 5,
      abgerufen: null,
      luftfahrzeuge: [],
    };
    if (!e.beispiel || e.einsatz.beendet) {
      return aus;
    }
    const jetzt = this.jetzt();
    const ort = (t: number) => {
      const w = (t / 120_000) * 2 * Math.PI;
      return {
        breite: BEISPIEL.pls.lat + 0.0054 * Math.sin(w),
        laenge: BEISPIEL.pls.lon + 0.008 * Math.cos(w),
        hoeheM: 300,
        zeit: iso(t),
      };
    };
    const jetztOrt = ort(jetzt);
    return {
      ...aus,
      an: true,
      abgerufen: iso(jetzt),
      luftfahrzeuge: [
        {
          hex: 'demo01',
          rufzeichen: 'DEMO1',
          kennzeichen: 'HB-ZDE',
          rettung: 'Rettungshelikopter (Demo)',
          typ: 'H145',
          beschreibung: null,
          helikopter: true,
          amBoden: false,
          breite: jetztOrt.breite,
          laenge: jetztOrt.laenge,
          hoeheM: 300,
          geschwindigkeitMs: 33,
          steigrateMs: 0,
          kurs: Math.round(((-(jetzt / 120_000) * 360) % 360) + 360) % 360,
          gesehen: iso(jetzt),
          spur: [8, 7, 6, 5, 4, 3, 2, 1].map((i) => ort(jetzt - i * 5000)),
        },
      ],
    };
  }

  /** Fahrzeuge im Beispiel (FZ-13): Tanklöschfahrzeug am PLS mit verladenem Boot, Anhänger daneben. */
  fahrzeuge(e: DemoEinsatz): FahrzeugeDto {
    if (!e.beispiel) {
      return { sichtbar: true, verbindbar: true, blassMin: 10, fahrzeuge: [] };
    }
    const gesehen = iso(this.jetzt() - 30_000);
    const basis = {
      artId: 'demo-art',
      batterieProzent: 80,
      genauigkeitM: 5,
      gesehen,
      symbol: null,
      maengel: [],
      nichtEinsatzbereit: null,
      vonHand: false,
      anBord: [],
      traeger: [],
    };
    const lat = BEISPIEL.pls.lat;
    const lon = BEISPIEL.pls.lon;
    return {
      sichtbar: true,
      verbindbar: true,
      blassMin: 10,
      fahrzeuge: [
        {
          ...basis,
          id: 'demo-fz-1',
          name: 'Mannschaftsfahrzeug (Demo)',
          kuerzel: 'MTF',
          art: 'Mannschaftsfahrzeug',
          farbe: '#1565c0',
          breite: lat + 0.0004,
          laenge: lon + 0.0006,
          nimmtPersonen: true,
          wasserfahrzeug: false,
          traegerId: null,
          anBord: e.kraefte.slice(0, 2).map((k) => k.kontoId),
        },
        {
          ...basis,
          id: 'demo-fz-2',
          name: 'Rettungsboot (Demo)',
          kuerzel: 'RB',
          art: 'Boot',
          farbe: '#ef6c00',
          breite: lat + 0.0004,
          laenge: lon + 0.0006,
          nimmtPersonen: true,
          wasserfahrzeug: true,
          traegerId: 'demo-fz-1',
          vonHand: true,
          maengel: ['Paddel fehlt'],
        },
      ],
    };
  }

  private log(e: DemoEinsatz): EinsatzlogDto[] {
    const nachrichten: EinsatzlogDto[] = e.nachrichten.map((n, i) => ({
      id: -(i + 1),
      art: 'nachricht',
      daten: { text: n.text },
      kontoId: n.kontoId,
      person: n.name,
      zeit: n.zeit,
    }));
    return [...e.log.map((z) => ({ ...z, person: this.name(z.kontoId) })), ...nachrichten].sort(
      (a, b) => a.zeit.localeCompare(b.zeit),
    );
  }

  private gewaessernetz(m: string, abfrage: string): DemoAntwort {
    if (m !== 'GET') {
      return ok();
    }
    // Wie der Server: Abfrage für die Overpass-Server, das Gerät fragt selbst (DM-03).
    const q = new URLSearchParams(abfrage);
    const r = q.get('radius');
    const teil = r
      ? `around:${r},${q.get('breite')},${q.get('laenge')}`
      : `${q.get('sued')},${q.get('west')},${q.get('nord')},${q.get('ost')}`;
    return ok({
      stand: 'Ausstehend',
      quelle: null,
      wege: [],
      server: [
        'https://overpass-api.de/api/interpreter',
        'https://overpass.kumi.systems/api/interpreter',
      ],
      abfrage: `[out:json][timeout:25];way(${teil})["waterway"~"^(river|stream|canal)$"];out geom;`,
    });
  }

  private standort(b: Record<string, unknown>): DemoAntwort {
    if (b['breite'] == null || b['laenge'] == null) {
      return ok();
    }
    for (const e of this.stand.einsaetze) {
      const k = this.ich(e);
      if (k && !e.einsatz.beendet) {
        k.breite = Number(b['breite']);
        k.laenge = Number(b['laenge']);
        k.standortZeit = iso(this.jetzt());
      }
    }
    return ok();
  }

  private starten(b: Record<string, unknown>): DemoAntwort {
    if (!this.stand.leitung) {
      return fehler(403, 'berechtigung.fehlt');
    }
    const meldung = String(b['meldung'] ?? '').trim();
    if (!meldung) {
      return fehler(400, 'einsatz.meldung');
    }
    const typ = String(b['einsatztypId'] ?? TYP_ID);
    const e = einsatzAnlegen(this.stand, typ, meldung, this.stand.ich, this.jetzt(), false);
    const vorgabe = this.stand.typen?.find((t) => t.id === typ);
    if (vorgabe) {
      e.einsatz.typname = vorgabe.name;
      e.einsatz.typfarbe = vorgabe.farbe;
      e.einsatz.kategorie = vorgabe.kategorie;
    }
    kraftAnlegen(e, this.stand.ich, 'demo-opt-leitung', null, this.jetzt());
    this.geaendert(e.einsatz.id);
    return ok(this.kurz(e));
  }

  private schreiben(
    e: DemoEinsatz,
    m: string,
    c: string | undefined,
    y: string | undefined,
    d: string | undefined,
    b: Record<string, unknown>,
  ): DemoAntwort | null {
    const ich = this.stand.ich.id;
    const jetzt = this.jetzt();
    if (e.einsatz.beendet && c !== 'gelesen') {
      return fehler(409, 'einsatz.beendet');
    }
    const nurLeitung = () => (this.leitung(e) ? null : fehler(403, 'einsatz.keine_leitung'));
    switch (`${m} ${c}${y ? '/' : ''}${y && d ? 'x/' + d : y ? 'x' : ''}`) {
      case 'POST annehmen': {
        const option = String(b['einrueckoptionId'] ?? OPTIONEN[0].id);
        const k = this.ich(e);
        if (k) {
          k.einrueckoptionId = option;
          k.leitung = OPTIONEN.find((o) => o.id === option)?.leitungsrechte ?? false;
          loggen(
            e,
            ich,
            'option',
            { option: OPTIONEN.find((o) => o.id === option)?.name ?? '' },
            jetzt,
          );
        } else {
          kraftAnlegen(e, this.stand.ich, option, null, jetzt);
        }
        return ok();
      }
      case 'POST notrufe': {
        if (!this.ich(e)) {
          return fehler(403, 'einsatz.keine_teilnahme');
        }
        const n = (e.notrufe ??= []);
        if (!n.some((x) => x.kontoId === ich)) {
          n.push({
            id: id(this.stand, 'sos'),
            kontoId: ich,
            ausgeloest: iso(jetzt),
            takt: e.takt,
            quittiert: null,
            quittiertVon: null,
          });
          loggen(e, ich, 'sos', {}, jetzt);
        }
        return ok();
      }
      case 'POST notrufe/x/quittieren': {
        const fehlt = nurLeitung();
        if (fehlt) {
          return fehlt;
        }
        const n = e.notrufe?.find((x) => x.id === y);
        if (!n) {
          return fehler(404, 'sicherheit.notruf_unbekannt');
        }
        this.quittieren(e, n, ich, jetzt);
        return ok();
      }
      case 'POST notrufe/x/beenden': {
        const n = e.notrufe?.find((x) => x.id === y);
        if (!n) {
          return fehler(404, 'sicherheit.notruf_unbekannt');
        }
        if (n.kontoId !== ich && !this.leitung(e)) {
          return fehler(403, 'einsatz.keine_leitung');
        }
        this.notrufBeenden(e, n, ich, jetzt);
        return ok();
      }
      case 'POST austreten':
        e.kraefte = e.kraefte.filter((k) => k.kontoId !== ich);
        loggen(e, ich, 'austritt', {}, jetzt);
        return ok();
      case 'POST beenden':
        return nurLeitung() ?? (this.beenden(e), ok());
      case 'POST gelesen':
        e.gelesenBis = iso(jetzt);
        return ok();
      case 'POST nachrichten': {
        if (!this.ich(e)) {
          return fehler(403, 'einsatz.nicht_teilnehmend');
        }
        const text = String(b['text'] ?? '').trim();
        if (!text) {
          return fehler(400, 'nachricht.leer');
        }
        e.nachrichten.push({
          id: `demo-n-${this.stand.zaehler++}`,
          kontoId: ich,
          name: this.stand.ich.name,
          text,
          empfaenger: (b['empfaenger'] as string[] | null) ?? [],
          breite: (b['breite'] as number | null) ?? null,
          laenge: (b['laenge'] as number | null) ?? null,
          zeit: iso(jetzt),
          anMich: false,
        });
        if (this.stand.simulation && e.kraefte.some((k) => k.kontoId !== ich)) {
          e.antworten.push({ takt: e.takt + 2, text: 'Verstanden.' });
        }
        return ok();
      }
      case 'PUT pls':
        return nurLeitung() ?? this.plsSetzen(e, b);
      case 'DELETE pls':
        return nurLeitung() ?? ((e.pls = null), loggen(e, ich, 'pls_entfernt', {}, jetzt), ok());
      case 'PUT fliessgeschwindigkeit': {
        const ms = Number(b['meterProSekunde']);
        if (!(ms > 0 && ms < 15)) {
          return fehler(400, 'lage.fliessgeschwindigkeit');
        }
        e.fliess = ms;
        loggen(e, ich, 'fliess', { ms: ms.toFixed(1) }, jetzt);
        return ok(this.lagebild(e));
      }
      case 'PUT flusssperren':
        return nurLeitung() ?? ((e.sperren = b['an'] !== false), ok(this.lagebild(e)));
      case 'POST markierungen': {
        const f = nurLeitung();
        if (f) {
          return f;
        }
        const punkte = ((b['punkte'] as number[][]) ?? []).map((p) => p.map(Number));
        if (!punkte.length) {
          return fehler(400, 'lage.punkte');
        }
        const form = (b['form'] as 'Punkt' | 'Linie' | 'Bereich') ?? 'Punkt';
        markierung(
          this.stand,
          e,
          ich,
          String(b['name'] ?? '').trim() || 'Markierung',
          form,
          punkte,
          String(b['farbe'] ?? '#ff4d2e'),
          jetzt,
        );
        return ok(e.markierungen[e.markierungen.length - 1]);
      }
      case 'DELETE markierungen/x': {
        const f = nurLeitung();
        if (f) {
          return f;
        }
        const mk = e.markierungen.find((x) => x.id === y);
        e.markierungen = e.markierungen.filter((x) => x.id !== y);
        if (mk) {
          loggen(e, ich, 'markierung_entfernt', { name: mk.name }, jetzt);
        }
        return ok();
      }
      case 'POST rettlinge': {
        const nummer = Math.max(0, ...e.rettlinge.map((r) => Number(r.nummer))) + 1;
        const name = (b['name'] as string | null)?.trim() || null;
        e.rettlinge.push({
          id: `demo-r-${this.stand.zaehler++}`,
          nummer,
          name,
          beschreibung: (b['beschreibung'] as string | null) ?? null,
          stand: 'Vermisst',
          breite: null,
          laenge: null,
          gerettet: null,
        });
        loggen(e, ich, 'rettling_neu', { nummer: String(nummer), name: name ?? '' }, jetzt);
        return ok(e.rettlinge[e.rettlinge.length - 1]);
      }
      case 'PUT rettlinge/x/gerettet': {
        const r = e.rettlinge.find((x) => x.id === y);
        if (!r) {
          return fehler(404, 'rettling.nicht_gefunden');
        }
        const gerettet = b['gerettet'] === true;
        r.gerettet = gerettet ? iso(jetzt) : null;
        r.stand = gerettet ? 'Gerettet' : r.breite != null ? 'StandortBekannt' : 'Vermisst';
        loggen(
          e,
          ich,
          gerettet ? 'rettling_gerettet' : 'rettling_vermisst',
          { nummer: String(r.nummer) },
          jetzt,
        );
        return ok();
      }
      case 'PUT rettlinge/x/fundort': {
        const r = e.rettlinge.find((x) => x.id === y);
        if (!r) {
          return fehler(404, 'rettling.nicht_gefunden');
        }
        r.breite = Number(b['breite']);
        r.laenge = Number(b['laenge']);
        r.stand = r.gerettet ? 'Gerettet' : 'StandortBekannt';
        loggen(e, ich, 'rettling_fundort', { nummer: String(r.nummer) }, jetzt);
        return ok();
      }
      case 'DELETE rettlinge/x': {
        const r = e.rettlinge.find((x) => x.id === y);
        e.rettlinge = e.rettlinge.filter((x) => x.id !== y);
        e.rettlingPls = e.rettlingPls.filter((x) => x.rettlingId !== y);
        if (r) {
          loggen(e, ich, 'rettling_entfernt', { nummer: String(r.nummer) }, jetzt);
        }
        return ok();
      }
      case 'PUT rettlinge/x/pls': {
        const r = e.rettlinge.find((x) => x.id === y);
        if (!r) {
          return fehler(404, 'rettling.nicht_gefunden');
        }
        e.rettlingPls = [
          ...e.rettlingPls.filter((x) => x.rettlingId !== y),
          {
            rettlingId: r.id,
            breite: Number(b['breite']),
            laenge: Number(b['laenge']),
            zeit: (b['zeit'] as string | null) ?? iso(jetzt),
          },
        ];
        loggen(e, ich, 'rettling_pls', { nummer: String(r.nummer) }, jetzt);
        return ok();
      }
      case 'DELETE rettlinge/x/pls':
        e.rettlingPls = e.rettlingPls.filter((x) => x.rettlingId !== y);
        return ok();
      case 'POST externe': {
        const f = nurLeitung();
        if (f) {
          return f;
        }
        const name = String(b['name'] ?? '').trim();
        if (!name) {
          return fehler(400, 'externe.name');
        }
        e.externe.push({
          id: `demo-x-${this.stand.zaehler++}`,
          name,
          kuerzel: (b['kuerzel'] as string | null) ?? null,
          farbe: (b['farbe'] as string | null) ?? '#555555',
          beschreibung: (b['beschreibung'] as string | null) ?? null,
          breite: (b['breite'] as number | null) ?? null,
          laenge: (b['laenge'] as number | null) ?? null,
          spezialrolleId: (b['spezialrolleId'] as string | null) ?? null,
        });
        loggen(e, ich, 'extern_neu', { name }, jetzt);
        return ok(e.externe[e.externe.length - 1]);
      }
      case 'DELETE externe/x': {
        const x = e.externe.find((z) => z.id === y);
        e.externe = e.externe.filter((z) => z.id !== y);
        if (x) {
          loggen(e, ich, 'extern_entfernt', { name: x.name }, jetzt);
        }
        return ok();
      }
      case 'PUT status': {
        const konto = (b['kontoId'] as string | null) ?? ich;
        if (konto !== ich && !this.leitung(e)) {
          return fehler(403, 'einsatz.keine_leitung');
        }
        const k = e.kraefte.find((z) => z.kontoId === konto);
        if (!k) {
          return fehler(404, 'einsatz.nicht_teilnehmend');
        }
        const code = b['code'] as string | null;
        if (code) {
          const s = DEMO_STATUS.find((x) => x.code === code);
          if (!s) {
            return fehler(400, 'status.unbekannt');
          }
          k.status = code;
          k.statusSeit = iso(jetzt);
          k.eta = code === 'travel' ? k.eta : null;
          loggen(e, ich, 'status', { person: k.name, status: s.name, code }, jetzt);
        }
        const min = b['etaMinuten'] as number | null;
        if (min != null) {
          k.eta = iso(jetzt + Number(min) * 60_000);
          k.etaQuelle = 'manuell';
          loggen(e, ich, 'eta', { person: k.name, minuten: String(min) }, jetzt);
        }
        return ok();
      }
      case 'PUT ziel': {
        const konto = (b['kontoId'] as string | null) ?? ich;
        if (konto !== ich && !this.leitung(e)) {
          return fehler(403, 'einsatz.keine_leitung');
        }
        const k = e.kraefte.find((z) => z.kontoId === konto);
        if (!k) {
          return fehler(404, 'einsatz.nicht_teilnehmend');
        }
        const art = String(b['art'] ?? 'keins');
        k.ziel = { art, id: null, name: null, breite: null, laenge: null, folgeziel: null };
        if (art !== 'keins' && k.status === 'site') {
          k.status = 'travel';
          k.statusSeit = iso(jetzt);
        }
        loggen(e, ich, 'ziel', { person: k.name, art, ziel: art }, jetzt);
        return ok();
      }
      case 'PUT einsatzkraefte/x/rolle': {
        const f = nurLeitung();
        if (f) {
          return f;
        }
        const k = e.kraefte.find((z) => z.kontoId === y);
        if (!k) {
          return fehler(404, 'einsatz.nicht_teilnehmend');
        }
        k.spezialrolleId = (b['spezialrolleId'] as string | null) ?? null;
        loggen(
          e,
          ich,
          'rolle',
          { person: k.name, rolle: ROLLEN.find((r) => r.id === k.spezialrolleId)?.name ?? '–' },
          jetzt,
        );
        return ok();
      }
      case 'DELETE einsatzkraefte/x': {
        const f = nurLeitung();
        if (f) {
          return f;
        }
        const k = e.kraefte.find((z) => z.kontoId === y);
        e.kraefte = e.kraefte.filter((z) => z.kontoId !== y);
        if (k) {
          loggen(e, ich, 'entfernt', { person: k.name }, jetzt);
        }
        return ok();
      }
      case 'POST beitritt':
        return nurLeitung() ?? ((e.einsatz.beitrittFuerAlle = b['alle'] !== false), ok());
      case 'POST nachbieten':
        return nurLeitung() ?? ok();
    }
    return null;
  }

  private plsSetzen(e: DemoEinsatz, b: Record<string, unknown>): DemoAntwort {
    const neu = !e.pls;
    const zeit = (b['zeit'] as string | null) ?? null;
    e.pls = {
      breite: Number(b['breite']),
      laenge: Number(b['laenge']),
      zeit: zeit ?? e.einsatz.alarmzeit,
      alarmzeit: !zeit,
    };
    loggen(
      e,
      this.stand.ich.id,
      neu ? 'pls' : 'pls_geaendert',
      { zeit: new Date(e.pls.zeit).toLocaleTimeString('de-CH') },
      this.jetzt(),
    );
    // Simulierte Kräfte eines selbst gestarteten Einsatzes fahren zum PLS (DM-05).
    for (const k of e.kraefte) {
      if (k.kontoId !== this.stand.ich.id && !e.beispiel) {
        e.ziele[k.kontoId] = versetzt(
          { lat: e.pls.breite as number, lon: e.pls.laenge as number },
          k.kontoId,
        );
      }
    }
    return ok();
  }

  private beenden(e: DemoEinsatz): void {
    e.einsatz.beendet = iso(this.jetzt());
    loggen(e, this.stand.ich.id, 'ende', {}, this.jetzt());
  }

  /**
   * Ein Schritt der Simulation (DM-05): Einsatzkräfte nehmen an und bewegen sich, im Beispiel übernehmen sie Rollen,
   * setzen Markierungen, senden Nachrichten und finden den Rettling. Antworten auf eigene Nachrichten kommen immer.
   */
  takt(): void {
    if (!this.stand.simulation) {
      return;
    }
    const jetzt = this.jetzt();
    for (const e of this.stand.einsaetze) {
      if (e.einsatz.beendet) {
        continue;
      }
      e.takt++;
      let anders = this.bewegen(e, jetzt);
      anders = (e.beispiel ? this.beispiel(e, jetzt) : this.eigener(e, jetzt)) || anders;
      anders = this.notrufe(e, jetzt) || anders;
      for (const a of e.antworten.filter((x) => x.takt <= e.takt)) {
        const k = e.kraefte.find((z) => z.kontoId !== this.stand.ich.id);
        if (k) {
          this.senden(e, k.kontoId, a.text, jetzt);
          anders = true;
        }
      }
      e.antworten = e.antworten.filter((x) => x.takt > e.takt);
      if (anders) {
        this.geaendert(e.einsatz.id);
      }
    }
  }

  /** Sicherheitsstand des Demos: nur der Notruf ist eingeschaltet (SO-07). */
  private sicherheit(e: DemoEinsatz): SicherheitsstandDto {
    const ich = this.stand.ich.id;
    const leitung = this.leitung(e);
    return {
      ...SICHERHEIT_AUS,
      notrufAn: true,
      notrufe: (e.notrufe ?? []).map((n) => {
        const k = e.kraefte.find((x) => x.kontoId === n.kontoId);
        return {
          id: n.id,
          kontoId: n.kontoId,
          name: this.name(n.kontoId) ?? '',
          ausgeloest: n.ausgeloest,
          automatisch: false,
          breite: k?.breite ?? null,
          laenge: k?.laenge ?? null,
          quittiert: n.quittiert,
          quittiertVon: n.quittiertVon ? (this.name(n.quittiertVon) ?? null) : null,
          eigener: n.kontoId === ich,
          darfBeenden: n.kontoId === ich || leitung,
        };
      }),
    };
  }

  private quittieren(e: DemoEinsatz, n: DemoNotruf, von: string, jetzt: number): void {
    if (n.quittiert) {
      return;
    }
    n.quittiert = iso(jetzt);
    n.quittiertVon = von;
    loggen(e, von, 'sos_quittiert', { person: this.name(n.kontoId) ?? '' }, jetzt);
  }

  private notrufBeenden(e: DemoEinsatz, n: DemoNotruf, von: string, jetzt: number): void {
    e.notrufe = (e.notrufe ?? []).filter((x) => x.id !== n.id);
    loggen(e, von, 'sos_ende', { person: this.name(n.kontoId) ?? '' }, jetzt);
  }

  /**
   * Notrufe der Simulation (SO-07): Ein eigener Notruf wird zwei Schritte später von der simulierten Einsatzleitung
   * quittiert; im Beispiel löst Carla einen Notruf aus, Beat quittiert ihn, und Carla beendet ihn wieder.
   */
  private notrufe(e: DemoEinsatz, jetzt: number): boolean {
    let a = false;
    const ich = this.stand.ich.id;
    const leitung =
      e.kraefte.find((k) => k.kontoId !== ich && k.leitung) ??
      e.kraefte.find((k) => k.kontoId !== ich);
    for (const n of e.notrufe ?? []) {
      if (n.kontoId === ich && !n.quittiert && leitung && e.takt >= n.takt + 2) {
        this.quittieren(e, n, leitung.kontoId, jetzt);
        a = true;
      }
    }
    if (!e.beispiel) {
      return a;
    }
    const [beat, carla] = PERSONEN;
    a =
      this.einmal(e, 'sos', 25, () => {
        (e.notrufe ??= []).push({
          id: id(this.stand, 'sos'),
          kontoId: carla.id,
          ausgeloest: iso(jetzt),
          takt: e.takt,
          quittiert: null,
          quittiertVon: null,
        });
        loggen(e, carla.id, 'sos', {}, jetzt);
      }) || a;
    a =
      this.einmal(e, 'sos_quittiert', 28, () => {
        const n = e.notrufe?.find((x) => x.kontoId === carla.id);
        if (n) {
          this.quittieren(e, n, beat.id, jetzt);
        }
      }) || a;
    a =
      this.einmal(e, 'sos_ende', 33, () => {
        const n = e.notrufe?.find((x) => x.kontoId === carla.id);
        if (n) {
          this.notrufBeenden(e, n, carla.id, jetzt);
          this.senden(e, carla.id, 'Fehlalarm, bin ausgerutscht – alles in Ordnung.', jetzt);
        }
      }) || a;
    return a;
  }

  private bewegen(e: DemoEinsatz, jetzt: number): boolean {
    let anders = false;
    for (const k of e.kraefte) {
      const ziel = e.ziele[k.kontoId];
      if (!ziel || k.breite == null || k.laenge == null) {
        continue;
      }
      const von = { lat: Number(k.breite), lon: Number(k.laenge) };
      const tempo = distanz(von, ziel) > 400 ? AUTO_MS : FUSS_MS;
      const p = schritt(von, ziel, tempo * TAKT_S);
      if (p.lat !== von.lat || p.lon !== von.lon) {
        k.breite = p.lat;
        k.laenge = p.lon;
        k.standortZeit = iso(jetzt);
        anders = true;
      }
    }
    return anders;
  }

  private senden(e: DemoEinsatz, von: string, text: string, jetzt: number): void {
    e.nachrichten.push({
      id: `demo-n-${this.stand.zaehler++}`,
      kontoId: von,
      name: this.name(von) ?? '',
      text,
      empfaenger: [],
      breite: null,
      laenge: null,
      zeit: iso(jetzt),
      anMich: true,
    });
    this.beiNachricht?.(e.einsatz.id, this.name(von) ?? '', text);
  }

  /** Einmalige Schritte; true, wenn der Schritt neu ausgeführt wurde. */
  private einmal(e: DemoEinsatz, schluessel: string, ab: number, f: () => void): boolean {
    if (e.takt < ab || e.schritte.includes(schluessel)) {
      return false;
    }
    e.schritte.push(schluessel);
    f();
    return true;
  }

  private beispiel(e: DemoEinsatz, jetzt: number): boolean {
    const [beat, , david, eva, fabio] = PERSONEN;
    const anfahrt = (p: { id: string; name: string }, start: LL, ziel: LL) => {
      kraftAnlegen(e, p, 'demo-opt-ort', start, jetzt);
      e.ziele[p.id] = ziel;
    };
    const kraft = (kid: string) => e.kraefte.find((k) => k.kontoId === kid);
    let a = false;
    a =
      this.einmal(e, 'david', 3, () =>
        anfahrt(david, { lat: 47.0435, lon: 8.3205 }, BEISPIEL.pls),
      ) || a;
    a =
      this.einmal(e, 'eva', 6, () => anfahrt(eva, { lat: 47.0612, lon: 8.3132 }, BEISPIEL.ufer)) ||
      a;
    a =
      this.einmal(e, 'nachricht1', 9, () =>
        this.senden(e, PERSONEN[1].id, 'Sind am rechten Ufer, suchen flussabwärts.', jetzt),
      ) || a;
    a = this.einmal(e, 'fabio', 12, () => anfahrt(fabio, BEISPIEL.depot, BEISPIEL.pls)) || a;
    a =
      this.einmal(e, 'posten', 15, () => {
        const k = kraft(david.id);
        if (k) {
          k.spezialrolleId = 'demo-rolle-posten';
          e.ziele[david.id] = BEISPIEL.posten;
          loggen(e, beat.id, 'rolle', { person: k.name, rolle: 'Posten' }, jetzt);
        }
      }) || a;
    a =
      this.einmal(e, 'linie', 20, () =>
        markierung(
          this.stand,
          e,
          beat.id,
          'Absuche linkes Ufer',
          'Linie',
          [
            [47.0531, 8.3036],
            [47.0552, 8.3001],
            [47.0571, 8.2961],
          ],
          '#8e44ad',
          jetzt,
        ),
      ) || a;
    a =
      this.einmal(e, 'sichtung', 35, () => {
        markierung(
          this.stand,
          e,
          eva.id,
          'Sichtung Kleidungsstück',
          'Punkt',
          [[47.0563, 8.2978]],
          '#e74c3c',
          jetzt,
        );
        this.senden(
          e,
          eva.id,
          'Rote Jacke im Wasser gesehen, treibt Richtung Geissmattbrücke.',
          jetzt,
        );
      }) || a;
    a =
      this.einmal(e, 'fund', 50, () => {
        const r = e.rettlinge[0];
        if (r && r.stand === 'Vermisst') {
          r.breite = BEISPIEL.fundort.lat;
          r.laenge = BEISPIEL.fundort.lon;
          r.stand = 'StandortBekannt';
          loggen(e, eva.id, 'rettling_fundort', { nummer: String(r.nummer) }, jetzt);
          e.ziele[eva.id] = BEISPIEL.fundort;
          e.ziele[PERSONEN[1].id] = BEISPIEL.fundort;
        }
      }) || a;
    a =
      this.einmal(e, 'gerettet', 70, () => {
        const r = e.rettlinge[0];
        if (r && !r.gerettet) {
          r.gerettet = iso(jetzt);
          r.stand = 'Gerettet';
          loggen(e, eva.id, 'rettling_gerettet', { nummer: String(r.nummer) }, jetzt);
          this.senden(
            e,
            eva.id,
            'Person geborgen und bei Bewusstsein, Sanität bitte zur Einwasserstelle Geissmatt.',
            jetzt,
          );
        }
      }) || a;
    return a;
  }

  /** Selbst gestarteter Einsatz: drei Kräfte nehmen an und fahren zum PLS bzw. zum eigenen Standort (DM-05). */
  private eigener(e: DemoEinsatz, jetzt: number): boolean {
    let a = false;
    PERSONEN.slice(0, 3).forEach((p, i) => {
      a =
        this.einmal(e, 'annahme-' + p.id, 2 + i * 3, () => {
          const ich = this.ich(e);
          const mitte: LL = e.pls
            ? { lat: Number(e.pls.breite), lon: Number(e.pls.laenge) }
            : ich?.breite != null
              ? { lat: Number(ich.breite), lon: Number(ich.laenge) }
              : BEISPIEL.pls;
          const start = { lat: mitte.lat + 0.012 * (i - 1), lon: mitte.lon + 0.018 };
          kraftAnlegen(e, p, i === 0 ? 'demo-opt-depot' : 'demo-opt-ort', start, jetzt);
          e.ziele[p.id] = versetzt(mitte, p.id);
        }) || a;
    });
    return a;
  }
}

/** Leicht versetztes Ziel je Person, damit die Marken sich nicht überdecken. */
function versetzt(p: LL, kontoId: string): LL {
  const n = Number(kontoId.replace(/\D/g, '')) || 0;
  return { lat: p.lat + ((n % 3) - 1) * 0.0004, lon: p.lon + ((n % 5) - 2) * 0.0004 };
}

const SICHERHEIT_AUS: SicherheitsstandDto = {
  hinweise: [],
  ichUeberwacht: false,
  kaelteschutz: [],
  kaelteschutze: [],
  meinKaelteschutz: '',
  notrufAn: false,
  notrufbedienung: { bestaetigen: false, countdownS: 5, haltenS: 2 },
  notrufe: [],
  temperatur: null,
  totmann: [],
  totmannAn: false,
  wasserzeitAn: false,
  wasserzeiten: [],
};
