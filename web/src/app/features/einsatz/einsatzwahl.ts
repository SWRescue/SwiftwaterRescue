/** Auf dem Gerät gemerkte Wahl des angezeigten Einsatzes bei parallelen Einsätzen (EI-35). */
export interface LaufenderEinsatz {
  id: string;
  alarmzeit: string;
  teilnehmend: boolean;
  beendet?: string | null;
}

const schluessel = (mandant: string) => `sw_einsatz_wahl_${mandant}`;

export function einsatzMerken(mandant: string, id: string | null): void {
  try {
    if (id) {
      localStorage.setItem(schluessel(mandant), id);
    } else {
      localStorage.removeItem(schluessel(mandant));
    }
  } catch {
    // Ohne Speicher (privater Modus) gilt die Vorgabe.
  }
}

export function gemerkterEinsatz(mandant: string): string | null {
  try {
    return localStorage.getItem(schluessel(mandant));
  } catch {
    return null;
  }
}

/**
 * Angezeigter Einsatz: die gemerkte Wahl, solange der Einsatz läuft; sonst der neuste, an dem man
 * teilnimmt; sonst der neuste, den man sehen darf.
 */
export function angezeigterEinsatz<T extends LaufenderEinsatz>(
  einsaetze: readonly T[],
  gemerkt: string | null,
): T | null {
  const laufende = einsaetze
    .filter((e) => !e.beendet)
    .sort((a, b) => b.alarmzeit.localeCompare(a.alarmzeit));
  return (
    laufende.find((e) => e.id === gemerkt) ??
    laufende.find((e) => e.teilnehmend) ??
    laufende[0] ??
    null
  );
}
