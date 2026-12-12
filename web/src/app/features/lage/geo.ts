/**
 * Suchgebiet entlang des Gewässers, ETA, Flussdistanz und abgesuchte Strecken (SG-01…SG-20, FD-01, AS-01…AS-08).
 * Rechnet auf dem Gerät (ADR 0020) und ohne Leaflet, damit es testbar bleibt. Port von common.js der PHP-Version;
 * die native App rechnet gleich (mobile/app/lib/inc). Distanzen in Metern, Zeiten in Sekunden.
 */

export interface LL {
  lat: number;
  lon: number;
}

/** Gewässerweg aus OSM: Knoten-IDs und Punkte in gleicher Reihenfolge (Fliessrichtung). */
export interface Weg {
  id: number;
  knoten: number[];
  punkte: LL[];
  /** Meter ab Wegbeginn je Punkt (zwischengespeichert). */
  kum?: number[];
}

export interface Netz {
  wege: Weg[];
  proKnoten: Map<number, { w: Weg; k: number }[]>;
  /** Radius der Abfrage in Metern. */
  radius: number;
  /** Zwischenspeicher der ETA. */
  eta?: { ctx: Map<string, EtaCtx | null>; d: Map<string, number | null> };
}

/** Breite des Ufergebiets je Seite (SG-05). */
export const UFER_M = 30;
/** Höchstens so weit darf der PLS vom Gewässer liegen. */
export const FANG_M = 300;
/** Posten und Punkt-Sperren beenden das Suchgebiet in diesem Umkreis. */
export const POSTEN_M = 120;
/** Länge eines abgesuchten Abschnitts (AS-02). */
export const ABSCHNITT_M = 50;
const ETA_M = 150;
const ETA_MAX = 60_000;
const ERDE = 6_371_000;

const rad = (g: number) => (g * Math.PI) / 180;

/** Grosskreisdistanz (wie Leaflet). */
export function distanz(a: LL, b: LL): number {
  const s1 = Math.sin(rad(b.lat - a.lat) / 2);
  const s2 = Math.sin(rad(b.lon - a.lon) / 2);
  const x = s1 * s1 + Math.cos(rad(a.lat)) * Math.cos(rad(b.lat)) * s2 * s2;
  return 2 * ERDE * Math.atan2(Math.sqrt(x), Math.sqrt(1 - x));
}

/** Lot von p auf die Strecke a → b (eben gerechnet): Anteil t und Abstand d. */
export function lot(a: LL, b: LL, p: LL): { t: number; d: number } {
  const ky = 111_320;
  const kx = ky * Math.cos(rad(p.lat));
  const ax = (a.lon - p.lon) * kx;
  const ay = (a.lat - p.lat) * ky;
  const dx = (b.lon - a.lon) * kx;
  const dy = (b.lat - a.lat) * ky;
  const l = dx * dx + dy * dy;
  const t = l ? Math.max(0, Math.min(1, -(ax * dx + ay * dy) / l)) : 0;
  return { t, d: Math.hypot(ax + t * dx, ay + t * dy) };
}

export const streckenabstand = (a: LL, b: LL, p: LL) => lot(a, b, p).d;

const zwischen = (a: LL, b: LL, t: number): LL => ({
  lat: a.lat + (b.lat - a.lat) * t,
  lon: a.lon + (b.lon - a.lon) * t,
});

/** Netz aus den Wegen der API (GewaessernetzDto.wege: punkte = [[Breite, Länge], …]). */
export function netzAus(
  wege: { id: number; knoten: number[]; punkte: number[][] }[],
  radius: number,
): Netz {
  const proKnoten = new Map<number, { w: Weg; k: number }[]>();
  const liste = wege
    .filter((w) => w.knoten.length >= 2 && w.knoten.length === w.punkte.length)
    .map((w) => ({
      id: w.id,
      knoten: w.knoten,
      punkte: w.punkte.map(([lat, lon]) => ({ lat, lon })),
    }));
  for (const w of liste) {
    w.knoten.forEach((n, k) => {
      const l = proKnoten.get(n);
      if (l) {
        l.push({ w, k });
      } else {
        proKnoten.set(n, [{ w, k }]);
      }
    });
  }
  return { wege: liste, proKnoten, radius };
}

/** Radius des Gewässernetzes für eine Driftdistanz, auf 1 km aufgerundet (gleiche Abfrage auf allen Geräten, Server-Cache). */
export const netzRadius = (drift: number, weiter = 0) =>
  Math.ceil(Math.min(Math.max(5000, drift * 1.3, weiter), 30_000) / 1000) * 1000;

/** Radius, den Positionen flussabwärts für die ETA brauchen (5-km-Schritte, höchstens 30 km). */
export function netzWunsch(s: LL, weit: (LL & { max?: number })[]): number {
  let w = 0;
  for (const q of weit) {
    const d = distanz(s, q);
    if (d <= Math.min(q.max ?? 30_000, 30_000)) {
      w = Math.max(w, d);
    }
  }
  return w ? Math.min(Math.ceil((w + 1000) / 5000) * 5000, 30_000) : 0;
}

/** Posten bzw. Punkt-Sperre; r = Umkreis, ende = Grund für die Anzeige. */
export interface Posten extends LL {
  r?: number;
  ende: Ende;
}

/** Wo das Suchgebiet endet. */
export interface Ende {
  art: 'posten' | 'sperre';
  name: string;
}

/** Flusssperre (fester Standort mit Wirkung «Sperre»): Punkt, Linie oder Bereich. */
export interface Sperre extends LL {
  name: string;
  punkte?: number[][];
  linie?: boolean;
}

interface Kante {
  a: LL;
  b: LL;
  ende: Ende;
  s: number;
  n: number;
  w: number;
  e: number;
}

interface Kontext {
  posten: Posten[];
  kanten: Kante[];
  erledigt: Map<string, number>;
  ende: Ende | null;
  abdeckung?: Abdeckung;
}

export type Abdeckung = Map<number, { w: Weg; r: [number, number][] }>;

function sperrKontext(sperren: Sperre[]): { posten: Posten[]; kanten: Kante[] } {
  const posten: Posten[] = [];
  const kanten: Kante[] = [];
  for (const s of sperren) {
    const ende: Ende = { art: 'sperre', name: s.name };
    if (!s.punkte || s.punkte.length < 2) {
      posten.push({ lat: s.lat, lon: s.lon, ende });
      continue;
    }
    const p = s.punkte.map(([lat, lon]) => ({ lat, lon }));
    if (!s.linie) {
      p.push(p[0]);
    }
    for (let i = 1; i < p.length; i++) {
      const a = p[i - 1];
      const b = p[i];
      kanten.push({
        a,
        b,
        ende,
        s: Math.min(a.lat, b.lat),
        n: Math.max(a.lat, b.lat),
        w: Math.min(a.lon, b.lon),
        e: Math.max(a.lon, b.lon),
      });
    }
  }
  return { posten, kanten };
}

/** Erste Kante, die a → b schneidet. */
function kantenTreffer(kanten: Kante[], a: LL, b: LL): { t: number; ende: Ende } | null {
  let best: { t: number; ende: Ende } | null = null;
  const s = Math.min(a.lat, b.lat);
  const n = Math.max(a.lat, b.lat);
  const w = Math.min(a.lon, b.lon);
  const e = Math.max(a.lon, b.lon);
  for (const q of kanten) {
    if (q.n < s || q.s > n || q.e < w || q.w > e) {
      continue;
    }
    const dx = b.lon - a.lon;
    const dy = b.lat - a.lat;
    const ex = q.b.lon - q.a.lon;
    const ey = q.b.lat - q.a.lat;
    const den = dx * ey - dy * ex;
    if (!den) {
      continue;
    }
    const t = ((q.a.lon - a.lon) * ey - (q.a.lat - a.lat) * ex) / den;
    const u = ((q.a.lon - a.lon) * dy - (q.a.lat - a.lat) * dx) / den;
    if (t > 1e-9 && t <= 1 && u >= 0 && u <= 1 && (!best || t < best.t)) {
      best = { t, ende: q.ende };
    }
  }
  return best;
}

/** Erster Posten zwischen zwei Punkten des Flusslaufs (die Punkte liegen in OSM teils weit auseinander). */
function postenTreffer(posten: Posten[], a: LL, b: LL): { t: number; ende: Ende } | null {
  let best: { t: number; ende: Ende } | null = null;
  const ky = 111_320;
  for (const q of posten) {
    const kx = ky * Math.cos(rad(q.lat));
    const ax = (a.lon - q.lon) * kx;
    const ay = (a.lat - q.lat) * ky;
    const dx = (b.lon - a.lon) * kx;
    const dy = (b.lat - a.lat) * ky;
    const l = dx * dx + dy * dy;
    if (!l) {
      continue;
    }
    const t = -(ax * dx + ay * dy) / l;
    if (t <= 0 || t > 1) {
      continue;
    }
    if (Math.hypot(ax + t * dx, ay + t * dy) < (q.r ?? POSTEN_M) && (!best || t < best.t)) {
      best = { t, ende: q.ende };
    }
  }
  return best;
}

/** Posten auf den nächsten Wasserlauf setzen (r = 3 m): sonst beendet er an einer Verzweigung beide Arme. */
function postenFangen(netz: Netz, q: Posten): Posten {
  let bd = POSTEN_M;
  let bp: LL | null = null;
  for (const w of netz.wege) {
    const g = w.punkte;
    for (let j = 1; j < g.length; j++) {
      const l = lot(g[j - 1], g[j], q);
      if (l.d < bd) {
        bd = l.d;
        bp = zwischen(g[j - 1], g[j], l.t);
      }
    }
  }
  return bp ? { ...q, ...bp, r: 3 } : q;
}

const naechsterPunkt = (netz: Netz, p: LL) => {
  let best: { w: Weg; k: number } | null = null;
  let bd = Infinity;
  for (const w of netz.wege) {
    w.punkte.forEach((g, k) => {
      const d = distanz(g, p);
      if (d < bd) {
        bd = d;
        best = { w, k };
      }
    });
  }
  return { best: best as { w: Weg; k: number } | null, d: bd };
};

export function wegKum(w: Weg): number[] {
  if (!w.kum) {
    const c: number[] = [];
    w.punkte.forEach((p, j) => c.push(j ? c[j - 1] + distanz(w.punkte[j - 1], p) : 0));
    w.kum = c;
  }
  return w.kum;
}

function abdecken(a: Abdeckung, w: Weg, von: number, bis: number): void {
  if (!(bis > von)) {
    return;
  }
  const e = a.get(w.id);
  if (e) {
    e.r.push([von, bis]);
  } else {
    a.set(w.id, { w, r: [[von, bis]] });
  }
}

/**
 * Weg ab Punkt k flussabwärts über rest Meter, an Verzweigungen alle Äste (auch Arme, die mitten im Weg beginnen).
 * Jede Linie endet am ersten Posten bzw. an der ersten Flusssperre. null = von hier aus schon verfolgt.
 */
function folgen(
  netz: Netz,
  w: Weg,
  k: number,
  rest: number,
  gesehen: Set<number>,
  ctx: Kontext,
): LL[][] | null {
  const key = w.id + ':' + k;
  if ((ctx.erledigt.get(key) ?? -1) >= rest) {
    return null;
  }
  ctx.erledigt.set(key, rest);
  const pts: LL[] = [w.punkte[k]];
  const aus: LL[][] = [];
  const letzter = w.punkte.length - 1;
  const g2 = new Set(gesehen).add(w.id);
  const C = ctx.abdeckung ? wegKum(w) : null;
  const cv = (j: number, f: number) => {
    if (C && ctx.abdeckung) {
      abdecken(ctx.abdeckung, w, C[k], C[j] + (C[j + 1] - C[j]) * f);
    }
  };
  const posten = (p: LL) => {
    const po = ctx.posten.find((q) => distanz(p, q) < (q.r ?? POSTEN_M));
    if (po) {
      ctx.ende = po.ende;
    }
    return !!po;
  };
  const ast = (e: { w: Weg; k: number }, r: number) => {
    const s = folgen(netz, e.w, e.k, r, g2, ctx);
    return s ? s.map((b) => pts.concat(b.slice(1))) : [];
  };
  if (posten(pts[0])) {
    return [pts];
  }
  for (let j = k; j < letzter; j++) {
    for (const e of netz.proKnoten.get(w.knoten[j]) ?? []) {
      if (e.k === 0 && e.w !== w && !g2.has(e.w.id)) {
        aus.push(...ast(e, rest));
      }
    }
    const a = w.punkte[j];
    const b = w.punkte[j + 1];
    const d = distanz(a, b);
    const x1 = kantenTreffer(ctx.kanten, a, b);
    const x2 = postenTreffer(ctx.posten, a, b);
    const x = x1 && x2 ? (x1.t < x2.t ? x1 : x2) : (x1 ?? x2);
    if (x && d * x.t < rest) {
      pts.push(zwischen(a, b, x.t));
      ctx.ende = x.ende;
      cv(j, x.t);
      return [pts, ...aus];
    }
    if (d >= rest) {
      const f = rest / d;
      pts.push(zwischen(a, b, f));
      cv(j, f);
      return [pts, ...aus];
    }
    pts.push(b);
    rest -= d;
    if (posten(b)) {
      cv(j, 1);
      return [pts, ...aus];
    }
  }
  cv(letzter - 1, 1);
  const weiter = (netz.proKnoten.get(w.knoten[letzter]) ?? [])
    .filter((e) => !g2.has(e.w.id) && e.k < e.w.punkte.length - 1)
    .flatMap((e) => ast(e, rest));
  return weiter.length ? [...weiter, ...aus] : [pts, ...aus];
}

/** Ufergebiet beidseits einer Linie als Fläche (Web Mercator). */
export function korridor(pts: LL[], breite: number): LL[] {
  const R = 6_378_137;
  const k = breite / Math.cos(rad(pts[0].lat));
  const P = pts.map((p) => ({
    x: R * rad(p.lon),
    y: R * Math.log(Math.tan(Math.PI / 4 + rad(p.lat) / 2)),
  }));
  const zurueck = (x: number, y: number): LL => ({
    lat: ((2 * Math.atan(Math.exp(y / R)) - Math.PI / 2) * 180) / Math.PI,
    lon: (x / R) * (180 / Math.PI),
  });
  const A: LL[] = [];
  const B: LL[] = [];
  P.forEach((p, j) => {
    const a = P[Math.max(0, j - 1)];
    const b = P[Math.min(P.length - 1, j + 1)];
    let dx = b.x - a.x;
    let dy = b.y - a.y;
    const n = Math.hypot(dx, dy) || 1;
    dx /= n;
    dy /= n;
    A.push(zurueck(p.x - dy * k, p.y + dx * k));
    B.push(zurueck(p.x + dy * k, p.y - dx * k));
  });
  return A.concat(B.reverse());
}

export interface Flussgebiet {
  linien: LL[][];
  flaechen: LL[][];
  ende: Ende | null;
  laenge: number;
}

/** Suchgebiet ab PLS über die Driftdistanz; null = kein Gewässer nahe des PLS. */
export function flussgebiet(
  netz: Netz,
  pls: LL,
  drift: number,
  posten: Posten[],
  sperren: Sperre[],
  abdeckung?: Abdeckung,
): Flussgebiet | null {
  const { best, d } = naechsterPunkt(netz, pls);
  if (!best || d > FANG_M) {
    return null;
  }
  const sk = sperrKontext(sperren);
  const ctx: Kontext = {
    posten: posten.concat(sk.posten).map((q) => postenFangen(netz, q)),
    kanten: sk.kanten,
    erledigt: new Map(),
    ende: null,
    abdeckung,
  };
  const r: Flussgebiet = { linien: [], flaechen: [], ende: null, laenge: 0 };
  for (const pts of folgen(netz, best.w, best.k, drift, new Set(), ctx) ?? []) {
    if (pts.length < 2) {
      continue;
    }
    let len = 0;
    for (let j = 1; j < pts.length; j++) {
      len += distanz(pts[j - 1], pts[j]);
    }
    r.laenge = Math.max(r.laenge, len);
    r.linien.push(pts);
    r.flaechen.push(korridor(pts, UFER_M));
  }
  r.ende = ctx.ende;
  return r;
}

interface EtaCtx {
  best: { w: Weg; k: number };
  posten: Posten[];
  kanten: Kante[];
}

/**
 * Distanz entlang des Gewässers vom PLS bis zur Stelle, an der der Flusslauf an pt vorbeiführt (höchstens ETA_M daneben),
 * mit denselben Regeln wie das Suchgebiet. null = nicht flussabwärts erreichbar. Am Netz zwischengespeichert.
 */
export function flussdistanzBis(
  netz: Netz,
  pls: LL,
  pt: LL,
  posten: Posten[],
  sperren: Sperre[],
  schluessel: string,
): number | null {
  const c = (netz.eta ??= { ctx: new Map(), d: new Map() });
  const ck = pls.lat.toFixed(6) + ',' + pls.lon.toFixed(6) + '|' + schluessel;
  let x = c.ctx.get(ck);
  if (x === undefined) {
    const { best, d } = naechsterPunkt(netz, pls);
    const sk = sperrKontext(sperren);
    x =
      !best || d > FANG_M
        ? null
        : {
            best,
            posten: posten.concat(sk.posten).map((q) => postenFangen(netz, q)),
            kanten: sk.kanten,
          };
    c.ctx.set(ck, x);
  }
  if (!x) {
    return null;
  }
  const dk = ck + '|' + pt.lat.toFixed(5) + ',' + pt.lon.toFixed(5);
  if (c.d.has(dk)) {
    return c.d.get(dk) ?? null;
  }
  const o: { d: number | null } = { d: null };
  wandern(
    netz,
    x.best.w,
    x.best.k,
    0,
    new Set(),
    { posten: x.posten, kanten: x.kanten, erledigt: new Map() },
    pt,
    o,
  );
  c.d.set(dk, o.d);
  return o.d;
}

function wandern(
  netz: Netz,
  w: Weg,
  k: number,
  acc: number,
  gesehen: Set<number>,
  ctx: { posten: Posten[]; kanten: Kante[]; erledigt: Map<string, number> },
  pt: LL,
  o: { d: number | null },
): void {
  if (o.d != null && acc >= o.d) {
    return;
  }
  const key = w.id + ':' + k;
  if ((ctx.erledigt.get(key) ?? Infinity) <= acc) {
    return;
  }
  ctx.erledigt.set(key, acc);
  const g2 = new Set(gesehen).add(w.id);
  const letzter = w.punkte.length - 1;
  const treffer = (v: number) => {
    if (o.d == null || v < o.d) {
      o.d = v;
    }
  };
  const posten = (p: LL) => ctx.posten.some((q) => distanz(p, q) < (q.r ?? POSTEN_M));
  if (posten(w.punkte[k])) {
    if (distanz(w.punkte[k], pt) < ETA_M) {
      treffer(acc);
    }
    return;
  }
  // c = nächste Stelle im Band ETA_M: erst wenn der Abstand wieder zunimmt (bzw. am Ende), gilt sie als Treffer
  let c: { v: number; m: number } | null = null;
  const fertig = () => {
    if (c) {
      treffer(c.v);
    }
  };
  for (let j = k; j < letzter; j++) {
    for (const e of netz.proKnoten.get(w.knoten[j]) ?? []) {
      if (e.k === 0 && e.w !== w && !g2.has(e.w.id)) {
        wandern(netz, e.w, e.k, acc, g2, ctx, pt, o);
      }
    }
    const a = w.punkte[j];
    const b = w.punkte[j + 1];
    const d = distanz(a, b);
    const x1 = kantenTreffer(ctx.kanten, a, b);
    const x2 = postenTreffer(ctx.posten, a, b);
    const x = x1 && x2 ? (x1.t < x2.t ? x1 : x2) : (x1 ?? x2);
    const pr = lot(a, b, pt);
    if (pr.d < ETA_M && (!x || pr.t * d <= x.t * d + 50)) {
      if (c && pr.d >= c.m) {
        return fertig();
      }
      c = { v: acc + pr.t * d, m: pr.d };
    } else if (c) {
      return fertig();
    }
    if (x) {
      return fertig();
    }
    acc += d;
    if (acc > ETA_MAX || (!c && o.d != null && acc >= o.d)) {
      return fertig();
    }
    if (posten(b)) {
      const db = distanz(b, pt);
      if (db < ETA_M && (!c || db < c.m)) {
        c = { v: acc, m: 0 };
      }
      return fertig();
    }
  }
  fertig();
  if (o.d != null && acc >= o.d) {
    return;
  }
  for (const e of netz.proKnoten.get(w.knoten[letzter]) ?? []) {
    if (!g2.has(e.w.id) && e.k < e.w.punkte.length - 1) {
      wandern(netz, e.w, e.k, acc, g2, ctx, pt, o);
    }
  }
}

/* ---------- Suchgebiet aus mehreren PLS ---------- */

/** Ausgangspunkt der Drift: PLS des Einsatzes oder eines Rettlings mit den Namen der Vermissten. */
export interface Quelle extends LL {
  /** Beginn der Drift (Unix-Sekunden). */
  zeit: number;
  namen: string[];
}

/** Zustand des Gewässernetzes eines PLS. */
export type Netzstand = Netz | 'laedt' | { fehler: string };

/** Teilgebiet je PLS; grund erklärt den Kreis. */
export interface Teilgebiet {
  schluessel: string;
  quelle: Quelle;
  drift: number;
  flaechen: LL[][];
  linien: LL[][];
  kreis: (LL & { r: number }) | null;
  grund: 'laedt' | 'fehler' | 'kein_gewaesser' | 'zukunft' | null;
  fehler?: string;
  laenge: number;
  ende: Ende | null;
}

export interface Suchgebiet {
  teile: Teilgebiet[];
  /** Verfolgte Strecken je Weg (für die abgesuchten Abschnitte). */
  abdeckung: Abdeckung;
  /** ETA: wann das Suchgebiet eine Stelle flussabwärts erreicht; drinnen = schon erreicht, null = nicht. */
  eta(p: LL): { zeit: number; d: number } | 'drinnen' | null;
}

export const quellenSchluessel = (q: LL) => q.lat.toFixed(6) + ',' + q.lon.toFixed(6);

/**
 * Suchgebiet aus allen PLS. fliess = m/s, jetzt = Unix-Sekunden, netz(q) liefert das geladene Gewässernetz eines PLS
 * (das Laden übernimmt der Aufrufer, siehe Gewaessernetze).
 */
export function suchgebiet(
  quellen: Quelle[],
  fliess: number,
  jetzt: number,
  posten: Posten[],
  sperren: Sperre[],
  netz: (q: Quelle, drift: number) => Netzstand,
): Suchgebiet {
  const abdeckung: Abdeckung = new Map();
  const teile: Teilgebiet[] = [];
  const reichweite: { q: Quelle; drift: number; n: Netz }[] = [];
  for (const q of quellen) {
    const drift = fliess * (jetzt - q.zeit);
    const t: Teilgebiet = {
      schluessel: quellenSchluessel(q) + '@' + q.zeit,
      quelle: q,
      drift,
      flaechen: [],
      linien: [],
      kreis: null,
      grund: null,
      laenge: 0,
      ende: null,
    };
    teile.push(t);
    if (drift <= 0) {
      t.grund = 'zukunft';
      continue;
    }
    const kreis = (grund: Teilgebiet['grund']) => {
      t.kreis = { lat: q.lat, lon: q.lon, r: drift };
      t.grund = grund;
    };
    const n = netz(q, drift);
    if (n === 'laedt') {
      kreis('laedt');
      continue;
    }
    if ('fehler' in n) {
      kreis('fehler');
      t.fehler = n.fehler;
      continue;
    }
    const g = flussgebiet(n, q, drift, posten, sperren, abdeckung);
    if (!g) {
      kreis('kein_gewaesser');
      continue;
    }
    reichweite.push({ q, drift, n });
    t.flaechen = g.flaechen;
    t.linien = g.linien;
    t.laenge = g.laenge;
    t.ende = g.ende;
  }
  const pk = JSON.stringify([
    posten.map((p) => [p.lat, p.lon]),
    sperren.map((s) => [s.lat, s.lon, s.punkte]),
  ]);
  return {
    teile,
    abdeckung,
    eta: (p) => {
      let best: { zeit: number; d: number } | null = null;
      for (const r of reichweite) {
        const d = flussdistanzBis(r.n, r.q, p, posten, sperren, pk);
        if (d == null) {
          continue;
        }
        if (d <= r.drift) {
          return 'drinnen';
        }
        const zeit = r.q.zeit + d / fliess;
        if (!best || zeit < best.zeit) {
          best = { zeit, d: d - r.drift };
        }
      }
      return best;
    },
  };
}

/** Liegt p im Suchgebiet (Ufergebiet bzw. Kreis)? */
export function imSuchgebiet(s: Suchgebiet, p: LL): boolean {
  return s.teile.some(
    (t) =>
      (t.kreis && distanz(p, t.kreis) <= t.kreis.r) ||
      t.linien.some((l) => l.some((q, j) => j > 0 && streckenabstand(l[j - 1], q, p) <= UFER_M)),
  );
}

/** Abstand von p zum Suchgebiet in Metern; 0 = im Suchgebiet (MB-18). */
export function abstandSuchgebiet(s: Suchgebiet, p: LL): number {
  let best = Infinity;
  for (const t of s.teile) {
    if (t.kreis) {
      best = Math.min(best, Math.max(0, distanz(p, t.kreis) - t.kreis.r));
    }
    for (const l of t.linien) {
      for (let j = 1; j < l.length; j++) {
        best = Math.min(best, Math.max(0, streckenabstand(l[j - 1], l[j], p) - UFER_M));
      }
    }
  }
  return best;
}

/* ---------- Abgesuchte Strecken (AS) ---------- */

export interface Abschnitt {
  /** «Weg-ID:Nummer» ab Wegbeginn, stabil, wenn das Suchgebiet wächst. */
  k: string;
  w: number;
  i: number;
  pts: LL[];
  len: number;
  next: string[];
  /** Zeitpunkt (Unix-Sekunden), wann zuletzt abgesucht; null = offen. */
  at: number | null;
  konto: string | null;
  vonHand: boolean;
}

function wegStueck(w: Weg, C: number[], s0: number, s1: number): LL[] {
  const g = w.punkte;
  const bei = (s: number) => {
    let j = 0;
    while (j < C.length - 2 && C[j + 1] < s) {
      j++;
    }
    const f = C[j + 1] > C[j] ? Math.min(1, Math.max(0, (s - C[j]) / (C[j + 1] - C[j]))) : 0;
    return zwischen(g[j], g[j + 1], f);
  };
  const r = [bei(s0)];
  for (let j = 0; j < C.length; j++) {
    if (C[j] > s0 && C[j] < s1) {
      r.push(g[j]);
    }
  }
  r.push(bei(s1));
  return r;
}

/** Abschnitte von ABSCHNITT_M aus der Abdeckung des Suchgebiets, mit Nachbarn (auch an Verzweigungen). */
export function abschnitte(abdeckung: Abdeckung): Abschnitt[] {
  const aus = new Map<string, Abschnitt>();
  const bei = new Map<number, string[]>();
  abdeckung.forEach((e) => {
    const w = e.w;
    const C = wegKum(w);
    if (C.length < 2) {
      return;
    }
    const m: [number, number][] = [];
    [...e.r]
      .sort((a, b) => a[0] - b[0])
      .forEach((x) => {
        const l = m[m.length - 1];
        if (l && x[0] <= l[1] + 1) {
          l[1] = Math.max(l[1], x[1]);
        } else {
          m.push([x[0], x[1]]);
        }
      });
    for (const [a, b] of m) {
      for (let i = Math.floor(a / ABSCHNITT_M); i * ABSCHNITT_M < b; i++) {
        const s0 = Math.max(a, i * ABSCHNITT_M);
        const s1 = Math.min(b, (i + 1) * ABSCHNITT_M);
        const k = w.id + ':' + i;
        if (s1 - s0 < 1) {
          continue;
        }
        const o = aus.get(k);
        if (o && o.len >= s1 - s0) {
          continue;
        }
        aus.set(k, {
          k,
          w: w.id,
          i,
          pts: wegStueck(w, C, s0, s1),
          len: s1 - s0,
          next: [],
          at: null,
          konto: null,
          vonHand: false,
        });
      }
    }
  });
  abdeckung.forEach((e) => {
    const w = e.w;
    const C = wegKum(w);
    w.knoten.forEach((n, j) => {
      const i = Math.floor(C[j] / ABSCHNITT_M);
      const k = [w.id + ':' + i, w.id + ':' + (i - 1)].find(
        (x) => aus.has(x) && (x.endsWith(':' + i) || C[j] - i * ABSCHNITT_M < 1),
      );
      if (k) {
        const l = bei.get(n);
        if (l) {
          l.push(k);
        } else {
          bei.set(n, [k]);
        }
      }
    });
  });
  aus.forEach((s) => {
    const n = s.w + ':' + (s.i + 1);
    if (aus.has(n)) {
      s.next.push(n);
    }
  });
  bei.forEach((ks) => {
    for (let j = 1; j < ks.length; j++) {
      const erster = aus.get(ks[0]);
      if (erster && ks[j] !== ks[0] && !erster.next.includes(ks[j])) {
        erster.next.push(ks[j]);
      }
    }
  });
  return [...aus.values()];
}

/** Gemeldete Standorte (Rasterzellen) und von Hand gesetzte Abschnitte des Servers. */
export interface Absuchedaten {
  punkte: { lat: number; lon: number; zeit: number; konto: string | null }[];
  /** Schlüssel → Zeitpunkt, abgesucht (false = zurückgesetzt), Konto. */
  abschnitte: Map<string, { zeit: number; abgesucht: boolean; konto: string | null }>;
}

/**
 * Abdeckung: ein Abschnitt gilt als abgesucht mit der letzten Meldung höchstens UFER_M + sicht von der Gewässerachse;
 * «abgesucht» von Hand zählt mit seinem Zeitpunkt, «zurücksetzen» lässt ältere Meldungen nicht mehr zählen.
 */
export function abdeckungRechnen(segs: Abschnitt[], d: Absuchedaten, sicht: number): Abschnitt[] {
  const R = UFER_M + (sicht || 0);
  const G = 500;
  const zelle = new Map<string, Absuchedaten['punkte']>();
  for (const p of d.punkte) {
    const c = Math.floor(p.lat * G) + ':' + Math.floor(p.lon * G);
    const l = zelle.get(c);
    if (l) {
      l.push(p);
    } else {
      zelle.set(c, [p]);
    }
  }
  for (const s of segs) {
    const mk = d.abschnitte.get(s.k);
    const rst = mk && !mk.abgesucht ? mk.zeit : 0;
    let at = 0;
    let konto: string | null = null;
    let vonHand = false;
    const la = s.pts.map((p) => p.lat);
    const lo = s.pts.map((p) => p.lon);
    const dy = R / 111_320;
    const dx = R / (111_320 * Math.cos(rad(la[0])));
    for (
      let y = Math.floor((Math.min(...la) - dy) * G);
      y <= Math.floor((Math.max(...la) + dy) * G);
      y++
    ) {
      for (
        let x = Math.floor((Math.min(...lo) - dx) * G);
        x <= Math.floor((Math.max(...lo) + dx) * G);
        x++
      ) {
        for (const p of zelle.get(y + ':' + x) ?? []) {
          if (p.zeit <= at || p.zeit < rst) {
            continue;
          }
          for (let j = 1; j < s.pts.length; j++) {
            if (streckenabstand(s.pts[j - 1], s.pts[j], p) <= R) {
              at = p.zeit;
              konto = p.konto;
              break;
            }
          }
        }
      }
    }
    if (mk && mk.abgesucht && mk.zeit >= at) {
      at = mk.zeit;
      konto = mk.konto;
      vonHand = true;
    }
    s.at = at || null;
    s.konto = konto;
    s.vonHand = vonHand;
  }
  return segs;
}

/** Zusammenhängende Strecken mit demselben Zustand: Schlüssel → Gruppe. */
export function strecken(
  segs: Abschnitt[],
): Map<string, { keys: string[]; len: number; on: boolean; mitte: LL }> {
  const by = new Map(segs.map((s) => [s.k, s]));
  const par = new Map(segs.map((s) => [s.k, s.k]));
  const f = (k: string): string => {
    while (par.get(k) !== k) {
      par.set(k, par.get(par.get(k)!)!);
      k = par.get(k)!;
    }
    return k;
  };
  for (const s of segs) {
    for (const n of s.next) {
      const t = by.get(n);
      if (t && !!t.at === !!s.at) {
        par.set(f(s.k), f(n));
      }
    }
  }
  const g = new Map<
    string,
    { keys: string[]; segs: Abschnitt[]; len: number; on: boolean; mitte: LL }
  >();
  const r = new Map<string, { keys: string[]; len: number; on: boolean; mitte: LL }>();
  for (const s of segs) {
    const k = f(s.k);
    let x = g.get(k);
    if (!x) {
      x = { keys: [], segs: [], len: 0, on: !!s.at, mitte: s.pts[0] };
      g.set(k, x);
    }
    x.keys.push(s.k);
    x.segs.push(s);
    x.len += s.len;
    r.set(s.k, x);
  }
  g.forEach((x) => {
    const s = x.segs[Math.floor(x.segs.length / 2)];
    x.mitte = s.pts[Math.floor(s.pts.length / 2)];
  });
  return r;
}

/** Anteil abgesucht (nach Länge) und grösste Lücke. */
export function absucheZusammenfassung(
  segs: Abschnitt[],
): { prozent: number; luecke: number } | null {
  let tot = 0;
  let on = 0;
  for (const s of segs) {
    tot += s.len;
    if (s.at) {
      on += s.len;
    }
  }
  if (!tot) {
    return null;
  }
  let luecke = 0;
  new Set(strecken(segs).values()).forEach((x) => {
    if (!x.on) {
      luecke = Math.max(luecke, x.len);
    }
  });
  return { prozent: Math.round((on / tot) * 100), luecke };
}

/* ---------- Flussdistanz zwischen zwei Punkten (FD) ---------- */

interface Knoten extends LL {
  id: number;
  adj: [number, number, boolean][];
}
export type Graph = Map<number, Knoten>;

/** Gewässernetz als Graph: Nachbar, Meter, in Fliessrichtung. */
export function graph(netz: Netz): Graph {
  const g: Graph = new Map();
  const knoten = (id: number, p: LL) => {
    let n = g.get(id);
    if (!n) {
      n = { id, lat: p.lat, lon: p.lon, adj: [] };
      g.set(id, n);
    }
    return n;
  };
  for (const w of netz.wege) {
    for (let k = 1; k < w.knoten.length; k++) {
      const u = knoten(w.knoten[k - 1], w.punkte[k - 1]);
      const v = knoten(w.knoten[k], w.punkte[k]);
      const d = distanz(u, v);
      u.adj.push([v.id, d, true]);
      v.adj.push([u.id, d, false]);
    }
  }
  return g;
}

export interface Lotpunkt {
  e: number;
  u: number;
  v: number;
  du: number;
  dv: number;
  p: LL;
}

/** Nächster Punkt auf einem Abschnitt u → v (Fliessrichtung). */
export function fangen(g: Graph, p: LL): Lotpunkt | null {
  let best: Lotpunkt | null = null;
  g.forEach((u) =>
    u.adj.forEach(([vid, d, f]) => {
      if (!f) {
        return;
      }
      const v = g.get(vid)!;
      const l = lot(u, v, p);
      if (!best || l.d < best.e) {
        best = { e: l.d, u: u.id, v: vid, du: d * l.t, dv: d * (1 - l.t), p: zwischen(u, v, l.t) };
      }
    }),
  );
  return best;
}

function dijkstra(g: Graph, start: [number, number][], richtung: boolean) {
  const D = new Map<number, number>();
  const P = new Map<number, number | null>();
  const h: [number, number][] = [];
  const push = (c: number, id: number) => {
    h.push([c, id]);
    let i = h.length - 1;
    while (i) {
      const q = (i - 1) >> 1;
      if (h[q][0] <= h[i][0]) {
        break;
      }
      [h[q], h[i]] = [h[i], h[q]];
      i = q;
    }
  };
  const pop = () => {
    const t = h[0];
    const x = h.pop()!;
    if (h.length) {
      h[0] = x;
      let i = 0;
      for (;;) {
        const l = 2 * i + 1;
        const r = l + 1;
        let m = i;
        if (l < h.length && h[l][0] < h[m][0]) {
          m = l;
        }
        if (r < h.length && h[r][0] < h[m][0]) {
          m = r;
        }
        if (m === i) {
          break;
        }
        [h[m], h[i]] = [h[i], h[m]];
        i = m;
      }
    }
    return t;
  };
  for (const [id, c] of start) {
    if (!D.has(id) || c < D.get(id)!) {
      D.set(id, c);
      P.set(id, null);
      push(c, id);
    }
  }
  while (h.length) {
    const [c, id] = pop();
    if (c > D.get(id)!) {
      continue;
    }
    for (const [n, d, f] of g.get(id)!.adj) {
      if (richtung && !f) {
        continue;
      }
      const nc = c + d;
      if (!D.has(n) || nc < D.get(n)!) {
        D.set(n, nc);
        P.set(n, id);
        push(nc, n);
      }
    }
  }
  return { D, P };
}

/** Weg von A nach B entlang des Gewässers; richtung = nur flussabwärts. null = nicht verbunden. */
export function flussweg(
  g: Graph,
  A: Lotpunkt,
  B: Lotpunkt,
  richtung: boolean,
): { d: number; pts: LL[] } | null {
  let best: { d: number; nodes: number[] } | null = null;
  if (A.u === B.u && A.v === B.v && (!richtung || B.du >= A.du)) {
    best = { d: Math.abs(B.du - A.du), nodes: [] };
  }
  const start: [number, number][] = richtung
    ? [[A.v, A.dv]]
    : [
        [A.u, A.du],
        [A.v, A.dv],
      ];
  const { D, P } = dijkstra(g, start, richtung);
  const ziele: [number, number][] = richtung
    ? [[B.u, B.du]]
    : [
        [B.u, B.du],
        [B.v, B.dv],
      ];
  for (const [ende, plus] of ziele) {
    if (!D.has(ende)) {
      continue;
    }
    const d = D.get(ende)! + plus;
    if (!best || d < best.d) {
      const nodes: number[] = [];
      for (let n: number | null | undefined = ende; n != null; n = P.get(n)) {
        nodes.unshift(n);
      }
      best = { d, nodes };
    }
  }
  return best && { d: best.d, pts: [A.p, ...best.nodes.map((n) => g.get(n)!), B.p] };
}

/** WGS84 in Schweizer Landeskoordinaten LV95 (Näherung von swisstopo, auf etwa 1 m genau; EK-04). */
export function lv95(p: LL): { e: number; n: number } {
  const phi = (p.lat * 3600 - 169028.66) / 10000;
  const lam = (p.lon * 3600 - 26782.5) / 10000;
  const e =
    2600072.37 +
    211455.93 * lam -
    10938.51 * lam * phi -
    0.36 * lam * phi * phi -
    44.54 * lam * lam * lam;
  const n =
    1200147.07 +
    308807.95 * phi +
    3745.25 * lam * lam +
    76.63 * phi * phi -
    194.56 * lam * lam * phi +
    119.79 * phi * phi * phi;
  return { e: Math.round(e), n: Math.round(n) };
}

/** LV95 als «2 600 000 / 1 200 000». */
export function lv95Text(p: LL): string {
  const { e, n } = lv95(p);
  const f = (x: number) => String(x).replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
  return `${f(e)} / ${f(n)}`;
}

/** Grad, Minuten und Sekunden, z. B. «47° 3′ 2.5″ N, 8° 18′ 0.0″ E». */
export function gms(p: LL): string {
  const teil = (x: number, pos: string, neg: string) => {
    const a = Math.abs(x);
    let g = Math.floor(a);
    let m = Math.floor((a - g) * 60);
    let s = Math.round(((a - g) * 60 - m) * 600) / 10;
    if (s >= 60) {
      s = 0;
      m += 1;
    }
    if (m >= 60) {
      m = 0;
      g += 1;
    }
    return `${g}° ${m}′ ${s.toFixed(1)}″ ${x < 0 ? neg : pos}`;
  };
  return `${teil(p.lat, 'N', 'S')}, ${teil(p.lon, 'E', 'W')}`;
}

/** Koordinatensysteme der Anzeige (WZ-03); «aus» blendet Koordinaten aus. */
export const KOORDINATENSYSTEME = ['lv95', 'lv03', 'wgs84', 'wgs84dms', 'aus'] as const;

/** Koordinaten eines Punkts im gewählten System, leer bei «aus» (WZ-03). */
export function koordinatenText(p: LL, system: string): string {
  switch (system) {
    case 'aus':
      return '';
    case 'lv03': {
      const { e, n } = lv95(p);
      const f = (x: number) => String(x).replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
      return `${f(e - 2_000_000)} / ${f(n - 1_000_000)}`;
    }
    case 'wgs84':
      return `${p.lat.toFixed(5)}, ${p.lon.toFixed(5)}`;
    case 'wgs84dms':
      return gms(p);
    default:
      return lv95Text(p);
  }
}

/** Navigations-Apps mit Link zum Ziel (WZ-02); «geo» öffnet die Standard-App des Geräts. */
export const NAVIGATIONS_APPS = ['google', 'apple', 'waze', 'geo'] as const;

/** Link, der die Navigations-App mit dem Ziel öffnet. */
export function navigationsLink(app: string, p: LL): string {
  const z = `${p.lat.toFixed(6)},${p.lon.toFixed(6)}`;
  switch (app) {
    case 'apple':
      return `https://maps.apple.com/?daddr=${z}`;
    case 'waze':
      return `https://waze.com/ul?ll=${z}&navigate=yes`;
    case 'geo':
      return `geo:${z}?q=${z}`;
    default:
      return `https://www.google.com/maps/dir/?api=1&destination=${z}`;
  }
}

/**
 * Richtung, in die das Gerät gehalten wird, in Grad ab Nord (KA-17): iOS liefert
 * `webkitCompassHeading`, sonst `alpha` des absoluten Ereignisses; die Bildschirmdrehung wird abgezogen.
 */
export function kompassRichtung(
  e: { alpha: number | null; absolute?: boolean; webkitCompassHeading?: number },
  bildschirmWinkel = 0,
): number | null {
  if (typeof e.webkitCompassHeading === 'number' && Number.isFinite(e.webkitCompassHeading)) {
    return (e.webkitCompassHeading + bildschirmWinkel + 360) % 360;
  }
  if (e.alpha === null || !e.absolute) {
    return null;
  }
  return (360 - e.alpha + bildschirmWinkel + 360) % 360;
}
