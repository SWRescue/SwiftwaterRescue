import { DOCUMENT } from '@angular/common';
import { DestroyRef, effect, inject, signal } from '@angular/core';
import { FarbschemaService } from './farbschema.service';

interface Sperre {
  release(): Promise<void>;
  addEventListener(art: 'release', f: () => void): void;
}
interface MitWakeLock {
  wakeLock?: { request(art: 'screen'): Promise<Sperre> };
}

/** Ob der Browser den Bildschirm wach halten kann (FS-08). */
export const wachhaltenMoeglich = (): boolean =>
  typeof navigator !== 'undefined' && 'wakeLock' in navigator;

/**
 * Hält den Bildschirm wach, solange die aufrufende Ansicht (Lagekarte) offen und sichtbar ist und die Person
 * es im Profil eingeschaltet hat (FS-08). Nur im Injektionskontext aufrufen.
 */
export function bildschirmWachHalten(): void {
  const farbschema = inject(FarbschemaService);
  const dokument = inject(DOCUMENT);
  const sichtbar = signal(dokument.visibilityState === 'visible');
  let sperre: Sperre | null = null;
  let angefragt = false;

  const pruefen = async () => {
    const soll = farbschema.wachHalten() && sichtbar() && wachhaltenMoeglich();
    if (!soll) {
      const s = sperre;
      sperre = null;
      await s?.release().catch(() => undefined);
      return;
    }
    if (sperre || angefragt) {
      return;
    }
    angefragt = true;
    try {
      sperre = (await (navigator as MitWakeLock).wakeLock?.request('screen')) ?? null;
      sperre?.addEventListener('release', () => (sperre = null));
    } catch {
      sperre = null;
    } finally {
      angefragt = false;
    }
  };

  const wechsel = () => sichtbar.set(dokument.visibilityState === 'visible');
  dokument.addEventListener('visibilitychange', wechsel);
  effect(() => {
    farbschema.wachHalten();
    sichtbar();
    void pruefen();
  });
  inject(DestroyRef).onDestroy(() => {
    dokument.removeEventListener('visibilitychange', wechsel);
    void sperre?.release().catch(() => undefined);
  });
}
