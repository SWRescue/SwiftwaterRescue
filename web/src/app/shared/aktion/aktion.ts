import { signal } from '@angular/core';
import { fehlerSchluessel } from '../../core/fehler';

/** Meldung nach einer Aktion: Übersetzungsschlüssel und ob es ein Fehler war. */
export interface AktionMeldung {
  text: string;
  fehler: boolean;
}

/**
 * Zustand einer Seite mit Aktionen gegen die API: Knöpfe sperren, solange etwas läuft,
 * danach Erfolg oder Fehler melden.
 */
export class Aktion {
  readonly laeuft = signal(false);
  readonly meldung = signal<AktionMeldung | null>(null);

  /** Führt die Aufgabe aus; true bei Erfolg. Ohne Erfolgstext bleibt eine Meldung der Aufgabe stehen. */
  async ausfuehren(erfolg: string | null, aufgabe: () => Promise<unknown>): Promise<boolean> {
    this.laeuft.set(true);
    this.meldung.set(null);
    try {
      await aufgabe();
      if (erfolg && !this.meldung()) {
        this.meldung.set({ text: erfolg, fehler: false });
      }
      return true;
    } catch (fehler) {
      this.meldung.set({ text: fehlerSchluessel(fehler), fehler: true });
      return false;
    } finally {
      this.laeuft.set(false);
    }
  }
}

/** Leere Eingaben als null an die API. */
export const leer = (wert: string | null | undefined): string | null => wert?.trim() || null;
