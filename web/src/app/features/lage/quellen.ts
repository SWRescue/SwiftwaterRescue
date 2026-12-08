import { EinsatzLageDto } from '../../core/api/generiert/models/einsatz-lage-dto';
import { FesteStandorteDto } from '../../core/api/generiert/models/feste-standorte-dto';
import { LagebildDto } from '../../core/api/generiert/models/lagebild-dto';
import { Posten, Quelle, Sperre } from './geo';

const sek = (iso: string) => Math.floor(new Date(iso).getTime() / 1000);

/** Anzeigename eines Rettlings; ohne Namen mit Nummer (RE-01). */
export const rettlingName = (
  r: { name: string | null; nummer: number | string },
  unbekannt: string,
) => r.name?.trim() || `${unbekannt} ${r.nummer}`;

/**
 * Ausgangspunkte der Drift (SG-02, SG-03): je vermisster Rettling sein eigener PLS, sonst der PLS des Einsatzes.
 * Ohne erfasste Rettlinge gilt der PLS des Einsatzes. Gleicher Ort und gleiche Zeit werden zusammengefasst.
 */
export function quellen(lage: EinsatzLageDto, bild: LagebildDto, unbekannt: string): Quelle[] {
  const pls = bild.pls;
  const eigene = new Map(bild.rettlingPls.map((p) => [p.rettlingId, p]));
  const aus: Quelle[] = [];
  const dazu = (lat: number, lon: number, zeit: number, name: string | null) => {
    const q = aus.find((x) => x.lat === lat && x.lon === lon && x.zeit === zeit);
    if (q) {
      if (name) {
        q.namen.push(name);
      }
    } else {
      aus.push({ lat, lon, zeit, namen: name ? [name] : [] });
    }
  };
  if (!lage.rettlinge.length) {
    if (pls) {
      dazu(Number(pls.breite), Number(pls.laenge), sek(pls.zeit), null);
    }
    return aus;
  }
  for (const r of lage.rettlinge.filter((x) => x.stand === 'Vermisst')) {
    const p = eigene.get(r.id) ?? pls;
    if (p) {
      dazu(Number(p.breite), Number(p.laenge), sek(p.zeit), rettlingName(r, unbekannt));
    }
  }
  return aus;
}

/** Posten (SG-08): Einsatzkräfte und Externe mit einer Spezialrolle «Posten» und Standort. */
export function posten(lage: EinsatzLageDto): Posten[] {
  const ist = new Set(lage.spezialrollen.filter((r) => r.posten).map((r) => r.id));
  const aus: Posten[] = [];
  for (const k of lage.einsatzkraefte) {
    if (k.spezialrolleId && ist.has(k.spezialrolleId) && k.breite != null && k.laenge != null) {
      aus.push({
        lat: Number(k.breite),
        lon: Number(k.laenge),
        ende: { art: 'posten', name: k.name },
      });
    }
  }
  for (const x of lage.externe) {
    if (x.spezialrolleId && ist.has(x.spezialrolleId) && x.breite != null && x.laenge != null) {
      aus.push({
        lat: Number(x.breite),
        lon: Number(x.laenge),
        ende: { art: 'posten', name: x.name },
      });
    }
  }
  return aus;
}

/** Flusssperren (SG-17): feste Standorte mit einer Eigenschaft «Sperre», ausser abgeschaltet oder einzeln ausgenommen. */
export function sperren(bild: LagebildDto, fest: FesteStandorteDto | undefined): Sperre[] {
  const s = bild.flusssperren;
  if (!s?.an || !fest) {
    return [];
  }
  const sperrend = new Set(
    fest.eigenschaften.filter((e) => e.wirkung === 'Sperre' && e.aktiv).map((e) => e.id),
  );
  const aus = new Set(s.aus);
  return fest.standorte
    .filter((f) => f.aktiv && !aus.has(f.id) && f.eigenschaften.some((e) => sperrend.has(e)))
    .map((f) => ({
      lat: Number(f.breite),
      lon: Number(f.laenge),
      name: f.name,
      punkte: f.form === 'Punkt' ? undefined : f.punkte.map((p) => p.map(Number)),
      linie: f.form === 'Linie',
    }));
}
