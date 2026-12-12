import { describe, expect, it } from 'vitest';
import { ladeLaufzeitKonfiguration } from './laufzeit-konfiguration';

const antwort = (status: number, daten: unknown) =>
  Promise.resolve(new Response(JSON.stringify(daten), { status }));

describe('ladeLaufzeitKonfiguration', () => {
  it('liest die API-Adresse und entfernt den Schrägstrich am Ende', async () => {
    const konfiguration = await ladeLaufzeitKonfiguration(() =>
      antwort(200, { apiBasis: 'https://api.example.ch/' }),
    );
    expect(konfiguration.apiBasis).toBe('https://api.example.ch');
    expect(konfiguration.system).toBe('dev');
  });

  it('liest das System für die App-Symbole', async () => {
    const konfiguration = await ladeLaufzeitKonfiguration(() => antwort(200, { system: 'test' }));
    expect(konfiguration.system).toBe('test');
  });

  it('fällt ohne config.json auf die gleiche Adresse zurück', async () => {
    const konfiguration = await ladeLaufzeitKonfiguration(() => antwort(404, {}));
    expect(konfiguration.apiBasis).toBe('');
  });

  it('fällt bei einem Netzfehler auf die gleiche Adresse zurück', async () => {
    const konfiguration = await ladeLaufzeitKonfiguration(() =>
      Promise.reject(new Error('offline')),
    );
    expect(konfiguration.apiBasis).toBe('');
  });
});
