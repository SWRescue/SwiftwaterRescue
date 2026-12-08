import { KonzeptAnfrage } from '../../core/api/generiert/models/konzept-anfrage';
import { KonzeptDto } from '../../core/api/generiert/models/konzept-dto';
import { KonzeptelementDto } from '../../core/api/generiert/models/konzeptelement-dto';
import { leer } from '../../shared/aktion/aktion';
import {
  distanz,
  fangen,
  flussweg,
  graph,
  imSuchgebiet,
  LL,
  Netz,
  streckenabstand,
  Suchgebiet,
} from '../lage/geo';

/** Arten der Elemente eines Konzepts (KZ-03). */
export const ARTEN = [
  'posten',
  'markierung',
  'bereich',
  'linie',
  'extern',
  'nachricht',
  'nachbieten',
] as const;
export type Elementart = (typeof ARTEN)[number];

/** Verhalten eines Konzepts; leer = Verhalten des Einsatztyps (KZ-04). */
export const VERHALTEN = ['aus', 'hand', 'vorschlagen', 'automatisch'] as const;

/** Element im Formular; Punkte als Text, eine Zeile je Punkt «Breite, Länge». */
export interface Elemententwurf extends Omit<KonzeptelementDto, 'punkte'> {
  punkte: string;
}

/** Konzept im Formular; ohne Id = neu. */
export interface Konzeptentwurf {
  id: string | null;
  name: string;
  beschreibung: string;
  geltung: 'bereich' | 'gewaesser';
  bereich: string;
  a: string;
  b: string;
  linien: number[][][];
  km: number | null;
  puffer: number;
  verhalten: string;
  einsatztypen: string[];
  elemente: Elemententwurf[];
}

const zahl = (x: number | string) => (typeof x === 'number' ? x : Number(x));

/** Punkte als Text, eine Zeile je Punkt. */
export function punkteText(p: (number | string)[][] | null | undefined): string {
  return (p ?? []).map((q) => `${+zahl(q[0]).toFixed(6)}, ${+zahl(q[1]).toFixed(6)}`).join('\n');
}

/** Liest «Breite, Länge» je Zeile (auch mit Leerschlag getrennt); null bei ungültigen Zeilen. */
export function punkteLesen(text: string): number[][] | null {
  const aus: number[][] = [];
  for (const zeile of text.split(/\n/)) {
    const z = zeile.trim();
    if (!z) {
      continue;
    }
    const teile = z.split(/[\s,;]+/).filter((x) => x);
    if (teile.length !== 2) {
      return null;
    }
    const [lat, lon] = teile.map(Number);
    if (
      !Number.isFinite(lat) ||
      !Number.isFinite(lon) ||
      Math.abs(lat) > 90 ||
      Math.abs(lon) > 180
    ) {
      return null;
    }
    aus.push([lat, lon]);
  }
  return aus;
}

/** Ein Punkt aus dem Text oder null. */
export function punktLesen(text: string): number[] | null {
  const p = punkteLesen(text);
  return p?.length === 1 ? p[0] : null;
}

/** Neues Element mit eigener Id. */
export function neuesElement(art: Elementart): Elemententwurf {
  return {
    id: crypto.randomUUID(),
    art,
    vorausgewaehlt: true,
    name: '',
    farbe: art === 'bereich' || art === 'linie' ? '#ff4d2e' : null,
    symbol: null,
    punkte: '',
    text: '',
    spezialrolleId: null,
    rolleSetzen: false,
    personen: [],
    gruppen: [],
    fahrzeug: '',
    kuerzel: '',
    vorlageId: null,
  };
}

/** Leerer Entwurf. */
export function neuerEntwurf(): Konzeptentwurf {
  return {
    id: null,
    name: '',
    beschreibung: '',
    geltung: 'bereich',
    bereich: '',
    a: '',
    b: '',
    linien: [],
    km: null,
    puffer: 200,
    verhalten: '',
    einsatztypen: [],
    elemente: [],
  };
}

/** Entwurf aus den Daten eines Konzepts (auch aus «Aus Einsatz übernehmen»). */
export function entwurfAus(d: KonzeptAnfrage, id: string | null = null): Konzeptentwurf {
  return {
    id,
    name: d.name ?? '',
    beschreibung: d.beschreibung ?? '',
    geltung: d.geltung === 'gewaesser' ? 'gewaesser' : 'bereich',
    bereich: punkteText(d.bereich),
    a: d.a ? punkteText([d.a]) : '',
    b: d.b ? punkteText([d.b]) : '',
    linien: (d.linien ?? []).map((l) => l.map((p) => [zahl(p[0]), zahl(p[1])])),
    km: d.km == null ? null : zahl(d.km),
    puffer: zahl(d.puffer),
    verhalten: d.verhalten ?? '',
    einsatztypen: [...(d.einsatztypen ?? [])],
    elemente: (d.elemente ?? []).map((e) => ({
      ...e,
      personen: [...e.personen],
      gruppen: [...e.gruppen],
      punkte: punkteText(e.punkte),
    })),
  };
}

export const konzeptEntwurf = (k: KonzeptDto) => entwurfAus(k.daten, k.id);

/** Anfrage an den Server; null, wenn Koordinaten nicht lesbar sind. */
export function konzeptAnfrage(f: Konzeptentwurf): KonzeptAnfrage | null {
  const elemente: KonzeptelementDto[] = [];
  for (const e of f.elemente) {
    const punkte = punkteLesen(e.punkte);
    if (!punkte) {
      return null;
    }
    elemente.push({
      ...e,
      name: leer(e.name ?? ''),
      text: leer(e.text ?? ''),
      fahrzeug: leer(e.fahrzeug ?? ''),
      kuerzel: leer(e.kuerzel ?? ''),
      punkte,
    });
  }
  const gewaesser = f.geltung === 'gewaesser';
  const bereich = gewaesser ? [] : punkteLesen(f.bereich);
  const a = gewaesser ? punktLesen(f.a) : null;
  const b = gewaesser ? punktLesen(f.b) : null;
  if (!bereich || (gewaesser && (!a || !b))) {
    return null;
  }
  return {
    name: f.name.trim(),
    beschreibung: leer(f.beschreibung),
    geltung: f.geltung,
    bereich: gewaesser ? null : bereich,
    linien: gewaesser ? f.linien : null,
    a,
    b,
    puffer: f.puffer,
    km: gewaesser ? f.km : null,
    verhalten: f.verhalten || null,
    einsatztypen: f.einsatztypen,
    elemente,
  };
}

/** Rechteck [süd, west, nord, ost] um zwei Punkte mit Rand in Metern. */
export function rechteckUm(a: LL, b: LL, rand = 1000): [number, number, number, number] {
  const dLat = rand / 111_320;
  const dLon = rand / (111_320 * Math.cos((((a.lat + b.lat) / 2) * Math.PI) / 180));
  return [
    Math.min(a.lat, b.lat) - dLat,
    Math.min(a.lon, b.lon) - dLon,
    Math.max(a.lat, b.lat) + dLat,
    Math.max(a.lon, b.lon) + dLon,
  ];
}

/** Abschnitt von A nach B entlang des Gewässernetzes (KZ-02); null, wenn kein Weg. */
export function abschnitt(netz: Netz, a: LL, b: LL): { linien: number[][][]; km: number } | null {
  const g = graph(netz);
  const A = fangen(g, a);
  const B = fangen(g, b);
  if (!A || !B) {
    return null;
  }
  const w = flussweg(g, A, B, false);
  if (!w || w.pts.length < 2) {
    return null;
  }
  return {
    linien: [w.pts.map((p) => [+p.lat.toFixed(6), +p.lon.toFixed(6)])],
    km: Math.round(w.d / 10) / 100,
  };
}

/** Grobe Länge einer Linie in Metern (für die Anzeige). */
export function laenge(l: number[][]): number {
  let d = 0;
  for (let i = 1; i < l.length; i++) {
    d += distanz({ lat: l[i - 1][0], lon: l[i - 1][1] }, { lat: l[i][0], lon: l[i][1] });
  }
  return d;
}

/** Welche Felder ein Element braucht (Formular, wie die Prüfung im Server). */
export const braucht = {
  punkte: (a: string) => a !== 'nachricht' && a !== 'nachbieten',
  mehrerePunkte: (a: string) => a === 'bereich' || a === 'linie',
  name: (a: string) => a !== 'nachricht' && a !== 'nachbieten',
  farbe: (a: string) => a !== 'nachricht' && a !== 'nachbieten',
  symbol: (a: string) => a === 'posten' || a === 'markierung',
  text: (a: string) => a === 'posten' || a === 'nachricht' || a === 'extern',
  spezialrolle: (a: string) => a === 'posten' || a === 'extern',
  zuteilung: (a: string) => a === 'posten',
  gruppen: (a: string) => a === 'posten' || a === 'nachbieten',
  extern: (a: string) => a === 'extern',
};

const RANG: Record<string, number> = {
  vorschlag: 0,
  geladen: 1,
  passend: 2,
  verworfen: 3,
  entfernt: 4,
};

/** Reihenfolge im Fenster: Vorschläge, geladene, im Geltungsbereich, dann die übrigen. */
export function reihenfolge<T extends { zustand: string; trifft: boolean }>(liste: T[]): T[] {
  return [...liste].sort(
    (a, b) =>
      (RANG[a.zustand] ?? 9) - (RANG[b.zustand] ?? 9) || Number(b.trifft) - Number(a.trifft),
  );
}

/** Geltungsbereich eines Konzepts im Einsatz (Fläche oder Abschnitt mit Puffer). */
export interface Geltungsbereich {
  geltung: string;
  bereich: (number | string)[][];
  linien: (number | string)[][][];
  puffer: number | string;
}

const ll = (p: (number | string)[]): LL => ({ lat: zahl(p[0]), lon: zahl(p[1]) });

/** Liegt p im Polygon (Strahlverfahren)? */
export function imPolygon(polygon: LL[], p: LL): boolean {
  let drin = false;
  for (let i = 0, j = polygon.length - 1; i < polygon.length; j = i++) {
    const a = polygon[i];
    const b = polygon[j];
    if (
      a.lat > p.lat !== b.lat > p.lat &&
      p.lon < ((b.lon - a.lon) * (p.lat - a.lat)) / (b.lat - a.lat) + a.lon
    ) {
      drin = !drin;
    }
  }
  return drin;
}

/** Liegt p im Geltungsbereich (wie Konzept.Trifft im Server)? */
export function trifft(k: Geltungsbereich, p: LL): boolean {
  if (k.geltung === 'bereich') {
    return k.bereich.length >= 3 && imPolygon(k.bereich.map(ll), p);
  }
  const puffer = zahl(k.puffer);
  return k.linien.some((l) =>
    l.some((q, j) => j > 0 && streckenabstand(ll(l[j - 1]), ll(q), p) <= puffer),
  );
}

/**
 * Erreicht das Suchgebiet den Geltungsbereich (KZ-08)? Genähert über die Eckpunkte des Bereichs bzw. die Punkte
 * des Abschnitts im Suchgebiet und die Punkte der Uferlinien des Suchgebiets im Geltungsbereich.
 */
export function erreicht(s: Suchgebiet, k: Geltungsbereich): boolean {
  const eigene = k.geltung === 'bereich' ? k.bereich : k.linien.flat();
  if (eigene.some((p) => imSuchgebiet(s, ll(p)))) {
    return true;
  }
  return s.teile.some(
    (t) => t.linien.some((l) => l.some((p) => trifft(k, p))) || (!!t.kreis && trifft(k, t.kreis)),
  );
}

/** Abstand, bis zu dem eine Person einen Posten besetzt (KZ-06). */
export const BESETZT_M = 150;

/**
 * Wer besetzt einen Posten aus einem Konzept (KZ-06)? Personen mit der Spezialrolle des Auftrags, deren
 * Standort höchstens 150 m entfernt ist; null, wenn die Markierung kein Posten ist.
 */
export function besetzung(
  mk: {
    konzeptId?: string | null;
    auftragRolleId?: string | null;
    form: string;
    punkte: (number | string)[][];
  },
  kraefte: {
    name: string;
    spezialrolleId: string | null;
    breite: number | string | null;
    laenge: number | string | null;
  }[],
): string[] | null {
  if (!mk.konzeptId || !mk.auftragRolleId || mk.form !== 'Punkt' || !mk.punkte.length) {
    return null;
  }
  const ort = ll(mk.punkte[0]);
  return kraefte
    .filter(
      (k) =>
        k.spezialrolleId === mk.auftragRolleId &&
        k.breite != null &&
        k.laenge != null &&
        distanz(ort, { lat: zahl(k.breite), lon: zahl(k.laenge) }) <= BESETZT_M,
    )
    .map((k) => k.name);
}
