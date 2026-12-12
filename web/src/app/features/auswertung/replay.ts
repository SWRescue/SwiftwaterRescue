/** Reine Hilfen des Replays (AR-04): Interpolation, Spuren, aufgezeichnete Zeiträume. Zeiten in Sekunden ab Beginn. */

/** [Sekunden, Breite, Länge]. */
export type Spurpunkt = readonly number[];

/** Aufgezeichneter Zeitraum in Sekunden ab Beginn. */
export interface Zeitraum {
  von: number;
  bis: number;
}

/** Über Lücken von mehr als 120 s wird nicht interpoliert. */
export const LUECKE_S = 120;

/** Wählbare Spurlängen in Minuten: null = ganzer Verlauf, 0 = keine. */
export const SPURLAENGEN: readonly (number | null)[] = [null, 60, 30, 15, 10, 5, 2, 0];

/** Geschwindigkeiten des Abspielens. */
export const TEMPI = [1, 2, 5, 10, 30, 60, 120] as const;

/** Zeiträume in Sekunden ab Beginn; offene enden bei <code>ende</code>. */
export function zeitraeume(
  abschnitte: readonly { von: string; bis?: string | null }[],
  beginn: string,
  ende: string,
): Zeitraum[] {
  const b = Date.parse(beginn);
  const e = (Date.parse(ende) - b) / 1000;
  return abschnitte.map((a) => ({
    von: (Date.parse(a.von) - b) / 1000,
    bis: a.bis ? (Date.parse(a.bis) - b) / 1000 : e,
  }));
}

/** Zeitraum, in dem t liegt, oder null (Pause bzw. nicht aufgezeichnet). */
export function zeitraumBei(z: readonly Zeitraum[], t: number): Zeitraum | null {
  return z.find((x) => t >= x.von && t <= x.bis) ?? null;
}

/** Index des letzten Punkts mit Zeit ≤ t (binäre Suche), −1 wenn keiner. */
export function letzterIndex(punkte: readonly Spurpunkt[], t: number): number {
  let lo = 0;
  let hi = punkte.length - 1;
  let r = -1;
  while (lo <= hi) {
    const mitte = (lo + hi) >> 1;
    if (punkte[mitte][0] <= t) {
      r = mitte;
      lo = mitte + 1;
    } else {
      hi = mitte - 1;
    }
  }
  return r;
}

/**
 * Position zum Zeitpunkt: zwischen zwei Meldungen interpoliert (nicht über Lücken > 120 s), sonst die letzte.
 * In Pausen und vor der ersten Meldung des laufenden Zeitraums: keine Position.
 */
export function position(
  punkte: readonly Spurpunkt[],
  t: number,
  z: readonly Zeitraum[],
): [number, number] | null {
  const raum = zeitraumBei(z, t);
  const i = letzterIndex(punkte, t);
  if (!raum || i < 0 || punkte[i][0] < raum.von) {
    return null;
  }
  const p = punkte[i];
  const n = punkte[i + 1];
  if (n && n[0] <= raum.bis && n[0] - p[0] <= LUECKE_S && n[0] > p[0]) {
    const f = (t - p[0]) / (n[0] - p[0]);
    return [p[1] + (n[1] - p[1]) * f, p[2] + (n[2] - p[2]) * f];
  }
  return [p[1], p[2]];
}

/**
 * Spur bis t als Teilstücke [Breite, Länge][][]: getrennt an Lücken > 120 s und an Pausen, mit der interpolierten
 * Position am Ende. Länge in Minuten (null = ganzer Verlauf, 0 = keine).
 */
export function spur(
  punkte: readonly Spurpunkt[],
  t: number,
  z: readonly Zeitraum[],
  laenge: number | null,
): [number, number][][] {
  if (laenge === 0) {
    return [];
  }
  const ab = laenge === null ? -Infinity : t - laenge * 60;
  const ende = letzterIndex(punkte, t);
  const teile: [number, number][][] = [];
  let teil: [number, number][] = [];
  let vorher: Spurpunkt | null = null;
  for (let i = 0; i <= ende; i++) {
    const p = punkte[i];
    if (p[0] < ab) {
      vorher = p;
      continue;
    }
    const raum = zeitraumBei(z, p[0]);
    const bruch =
      !vorher ||
      !raum ||
      p[0] - vorher[0] > LUECKE_S ||
      zeitraumBei(z, vorher[0]) !== raum ||
      vorher[0] < ab;
    if (bruch && teil.length) {
      teile.push(teil);
      teil = [];
    }
    if (raum) {
      teil.push([p[1], p[2]]);
    }
    vorher = p;
  }
  const jetzt = position(punkte, t, z);
  if (jetzt && teil.length) {
    teil.push(jetzt);
  }
  if (teil.length) {
    teile.push(teil);
  }
  return teile.filter((x) => x.length > 1);
}

/** Sichtbar zum Zeitpunkt t (Markierungen, Nachrichten): erstellt ≤ t &lt; entfernt. */
export function sichtbarBei(
  t: number,
  beginn: string,
  erstellt: string,
  entfernt?: string | null,
): boolean {
  const b = Date.parse(beginn);
  const e = (Date.parse(erstellt) - b) / 1000;
  const w = entfernt ? (Date.parse(entfernt) - b) / 1000 : Infinity;
  return e <= t && t < w;
}

/** Zeit als hh:mm:ss ab Beginn bzw. als Uhrzeit. */
export function uhrzeit(beginn: string, t: number): string {
  return new Date(Date.parse(beginn) + t * 1000).toLocaleTimeString('de-CH');
}

/** Zustand einer Person zum Zeitpunkt t aus dem Einsatzlog (ST-11, SO-05). */
export interface Personenzustand {
  status?: string;
  notruf: boolean;
}

/** Logzeile, wie sie das Replay liefert. */
export interface Replaylogzeile {
  zeit: string;
  person?: string | null;
  art: string;
  daten: Record<string, string>;
}

/**
 * Status und laufende Notrufe je Person (Name) bis t: «status» setzt den Status, «sos»/«sos_auto» lösen aus (die
 * Person ist die meldende), «sos_ende» beendet (Person in den Daten).
 */
export function personenzustand(
  log: readonly Replaylogzeile[],
  beginn: string,
  t: number,
): Map<string, Personenzustand> {
  const grenze = Date.parse(beginn) + t * 1000;
  const r = new Map<string, Personenzustand>();
  const von = (name: string): Personenzustand => {
    let z = r.get(name);
    if (!z) {
      z = { notruf: false };
      r.set(name, z);
    }
    return z;
  };
  const zeilen = log
    .filter((z) => Date.parse(z.zeit) <= grenze)
    .sort((a, b) => Date.parse(a.zeit) - Date.parse(b.zeit));
  for (const z of zeilen) {
    if (z.art === 'status' && z.daten['person']) {
      von(z.daten['person']).status = z.daten['status'] || undefined;
    } else if ((z.art === 'sos' || z.art === 'sos_auto') && z.person) {
      von(z.person).notruf = true;
    } else if (z.art === 'sos_ende' && z.daten['person']) {
      von(z.daten['person']).notruf = false;
    }
  }
  return r;
}

/** Raster der Abdeckung wie die abgesuchten Strecken (SG-20): 4 Dezimalstellen. */
export const RASTER = 4;

/**
 * Abdeckung bis t (SG-26): besuchte Rasterzellen aller Personenspuren in aufgezeichneten Zeiträumen, als Südwest-Ecken
 * [Breite, Länge]. Wie live zählt jede Meldung; die Spur enthält nur aufgezeichnete Standorte.
 */
export function abdeckung(
  spuren: readonly (readonly Spurpunkt[])[],
  t: number,
  z: readonly Zeitraum[],
): [number, number][] {
  const f = 10 ** RASTER;
  const zellen = new Map<string, [number, number]>();
  for (const punkte of spuren) {
    const ende = letzterIndex(punkte, t);
    for (let i = 0; i <= ende; i++) {
      const p = punkte[i];
      if (!zeitraumBei(z, p[0])) {
        continue;
      }
      const b = Math.floor(p[1] * f);
      const l = Math.floor(p[2] * f);
      const k = `${b},${l}`;
      if (!zellen.has(k)) {
        zellen.set(k, [b / f, l / f]);
      }
    }
  }
  return [...zellen.values()];
}
