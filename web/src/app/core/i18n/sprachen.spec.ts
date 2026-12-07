import { describe, expect, it } from 'vitest';
import { startSprache } from './sprachen';

describe('startSprache', () => {
  it('nimmt die gespeicherte Wahl', () => {
    expect(startSprache('fr', ['it-CH'])).toBe('fr');
  });

  it('nimmt sonst die erste passende Sprache des Browsers', () => {
    expect(startSprache(null, ['rm-CH', 'it-CH', 'de-CH'])).toBe('it');
  });

  it('fällt auf Deutsch zurück', () => {
    expect(startSprache('xx', ['ja-JP'])).toBe('de');
  });
});
