/** Sprachen der Oberfläche; Deutsch (Schweiz) ist Quell- und Standardsprache. */
export const SPRACHEN = ['de', 'en', 'fr', 'it'] as const;
export type SprachCode = (typeof SPRACHEN)[number];
export const STANDARDSPRACHE: SprachCode = 'de';

const SPEICHER_SCHLUESSEL = 'sprache';

export function istSprache(wert: string | null | undefined): wert is SprachCode {
  return SPRACHEN.includes(wert as SprachCode);
}

/** Gespeicherte Wahl, sonst Sprache des Browsers, sonst Deutsch. */
export function startSprache(
  gespeichert: string | null = globalThis.localStorage?.getItem(SPEICHER_SCHLUESSEL),
  browser: readonly string[] = globalThis.navigator?.languages ?? [],
): SprachCode {
  if (istSprache(gespeichert)) {
    return gespeichert;
  }
  const passend = browser.map((s) => s.split('-')[0].toLowerCase()).find(istSprache);
  return passend ?? STANDARDSPRACHE;
}

export function speichereSprache(sprache: SprachCode): void {
  globalThis.localStorage?.setItem(SPEICHER_SCHLUESSEL, sprache);
}
