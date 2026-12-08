import { UebungselementDto } from '../../core/api/generiert/models/uebungselement-dto';

/** Arten der Übungselemente mit Symbol und Farbe für Liste und Karte (UE-02). */
export const ARTEN = {
  pls: { symbol: 'P', farbe: '#d32f2f' },
  rettling: { symbol: 'R', farbe: '#ef6c00' },
  sichtung: { symbol: 'S', farbe: '#f9a825' },
  extern: { symbol: 'E', farbe: '#2e7d32' },
  extern_weg: { symbol: '−', farbe: '#616161' },
} as const;

export type Elementart = keyof typeof ARTEN;

export const ART_LISTE = Object.keys(ARTEN) as Elementart[];

/** Anzeigename eines Elements: Art und Name bzw. das Element, auf das es sich bezieht. */
export function elementTitel(
  e: UebungselementDto,
  alle: UebungselementDto[],
  t: (k: string) => string,
): string {
  const art = t('uebung.art.' + e.daten.art);
  const bezug = e.daten.bezugId ? alle.find((x) => x.id === e.daten.bezugId) : undefined;
  const name = e.daten.name ?? (bezug ? bezug.daten.name : null);
  return name ? `${art}: ${name}` : art;
}

/** Standort eines Elements; «Externe entfernen» zeigt den Standort der Einsatzkraft. */
export function elementOrt(
  e: UebungselementDto,
  alle: UebungselementDto[],
): [number, number] | null {
  const q =
    e.daten.art === 'extern_weg' ? alle.find((x) => x.id === e.daten.bezugId)?.daten : e.daten;
  return q && q.breite !== null && q.laenge !== null ? [Number(q.breite), Number(q.laenge)] : null;
}
