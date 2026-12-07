import { DestroyRef, effect, inject, untracked } from '@angular/core';
import { EchtzeitService } from './echtzeit.service';

/** Abfrageintervall, solange keine Echtzeitverbindung besteht (ADR 0019). */
export const ABFRAGE_MS = 15_000;

/**
 * Lädt neu, sobald der Server eine Änderung meldet (alle Einsätze oder nur der gewählte),
 * und fragt ohne Echtzeitverbindung regelmässig ab. Im Injektionskontext aufrufen.
 */
export function neuLaden(laden: () => void, einsatzId?: () => string | undefined): void {
  const echtzeit = inject(EchtzeitService);
  effect(() => {
    const aenderung = echtzeit.aenderung();
    if (!aenderung) {
      return;
    }
    const id = einsatzId ? untracked(einsatzId) : undefined;
    if (!id || id === aenderung.einsatzId) {
      untracked(laden);
    }
  });
  const zeitgeber = setInterval(() => {
    if (!echtzeit.verbunden() && document.visibilityState === 'visible') {
      laden();
    }
  }, ABFRAGE_MS);
  inject(DestroyRef).onDestroy(() => clearInterval(zeitgeber));
}
