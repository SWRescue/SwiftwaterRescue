import { formatDate, formatNumber } from '@angular/common';
import { gebietsschema } from './gebietsschema';

describe('gebietsschema (ML-05)', () => {
  it('ordnet die Sprachen Schweizer Formaten zu', () => {
    expect(gebietsschema('de')).toBe('de-CH');
    expect(gebietsschema('fr')).toBe('fr-CH');
    expect(gebietsschema('it')).toBe('it-CH');
    expect(gebietsschema('en')).toBe('en-CH');
    expect(gebietsschema('xx')).toBe('de-CH');
  });

  it('formatiert Datum und Zahlen je Sprache', () => {
    const d = new Date(2026, 11, 12, 9, 5);
    expect(formatDate(d, 'shortDate', gebietsschema('de'))).toBe('12.12.26');
    expect(formatNumber(1234.5, gebietsschema('de'), '1.1-1')).toBe('1’234.5');
    expect(formatNumber(1234.5, gebietsschema('fr'), '1.1-1')).toMatch(/1\s?234,5/);
  });
});
