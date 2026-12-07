import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { fehlerSchluessel } from './fehler';

describe('fehlerSchluessel', () => {
  it('nimmt den Code der ProblemDetails', () => {
    const fehler = new HttpErrorResponse({ status: 400, error: { code: 'passwort.zu_kurz' } });
    expect(fehlerSchluessel(fehler)).toBe('fehler.passwort.zu_kurz');
  });

  it('packt Fehler aus resource() aus', () => {
    const innen = new HttpErrorResponse({ status: 403, error: { code: 'berechtigung.fehlt' } });
    expect(fehlerSchluessel(new Error('verpackt', { cause: innen }))).toBe(
      'fehler.berechtigung.fehlt',
    );
  });

  it('meldet einen fehlenden Server', () => {
    expect(fehlerSchluessel(new HttpErrorResponse({ status: 0 }))).toBe('fehler.allgemein.offline');
  });

  it('übernimmt keine fremden Schlüssel', () => {
    const fehler = new HttpErrorResponse({ status: 400, error: { code: '<b>x</b>' } });
    expect(fehlerSchluessel(fehler)).toBe('fehler.allgemein.unerwartet');
    expect(fehlerSchluessel('kaputt')).toBe('fehler.allgemein.unerwartet');
  });
});
