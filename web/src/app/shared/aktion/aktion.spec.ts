import { describe, expect, it } from 'vitest';
import { Aktion, leer } from './aktion';

describe('Aktion', () => {
  it('meldet Erfolg und gibt die Knöpfe wieder frei', async () => {
    const aktion = new Aktion();
    const ok = await aktion.ausfuehren('gespeichert', async () => {
      expect(aktion.laeuft()).toBe(true);
    });
    expect(ok).toBe(true);
    expect(aktion.laeuft()).toBe(false);
    expect(aktion.meldung()).toEqual({ text: 'gespeichert', fehler: false });
  });

  it('meldet Fehler als Übersetzungsschlüssel', async () => {
    const aktion = new Aktion();
    const ok = await aktion.ausfuehren('gespeichert', () => Promise.reject(new Error('x')));
    expect(ok).toBe(false);
    expect(aktion.meldung()?.fehler).toBe(true);
    expect(aktion.meldung()?.text).toMatch(/^fehler\./);
  });

  it('wandelt leere Eingaben in null', () => {
    expect(leer('  ')).toBeNull();
    expect(leer(undefined)).toBeNull();
    expect(leer(' a ')).toBe('a');
  });
});
