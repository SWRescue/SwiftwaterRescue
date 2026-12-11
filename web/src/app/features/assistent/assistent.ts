import type { Assistentmodus } from '../../core/api/generiert/models';

/** Funktionen des AI-Assistenten (AI-02, AI-08), wie der Server sie kennt. */
export const FUNKTIONEN = ['aar', 'log', 'sit', 'plan', 'stats', 'chat'] as const;
export type Assistentfunktion = (typeof FUNKTIONEN)[number];

export const MODI: Assistentmodus[] = ['Aus', 'AufAbruf', 'Begleitend'];

/** Bereich der Verwaltung (ohne Einsatz). */
export const VERWALTUNG = 'adm';

/** Begleitender Vorschlag in der Lage: höchstens alle fünf Minuten neu. */
export const BEGLEITEND_MS = 5 * 60_000;

/** Ein Wortwechsel der freien Fragen; nur im Fenster, nie gespeichert (AI-08). */
export interface Wortwechsel {
  frage: string;
  antwort: string;
}

/** Höchstens zehn Wortwechsel gehen als Verlauf mit. */
export const VERLAUF_MAX = 10;

/** Die letzten Wortwechsel für die Anfrage. */
export function verlaufFuer(liste: readonly Wortwechsel[]): Wortwechsel[] {
  return liste.slice(-VERLAUF_MAX);
}
