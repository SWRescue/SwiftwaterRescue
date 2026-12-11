import { describe, expect, it } from 'vitest';
import { oeffentlicheSperren } from './oeffentlich';
import { oeffentlichAdresse } from './oeffentlich-schalter';

describe('Öffentliche Ansicht', () => {
  it('baut den Link mit Mandant und Token', () => {
    expect(oeffentlichAdresse('sws a', 'ab12')).toBe(`${location.origin}/oeffentlich/sws%20a/ab12`);
  });

  it('übernimmt Flusssperren ohne Namen fürs Suchgebiet', () => {
    const s = oeffentlicheSperren([
      { breite: '47.1', laenge: 8.2, form: 'Punkt', punkte: [] },
      {
        breite: 47,
        laenge: 8,
        form: 'Linie',
        punkte: [
          [47, 8],
          ['47.01', '8.01'],
        ],
      },
    ]);
    expect(s[0]).toEqual({ lat: 47.1, lon: 8.2, name: '', punkte: undefined, linie: false });
    expect(s[1].linie).toBe(true);
    expect(s[1].punkte).toEqual([
      [47, 8],
      [47.01, 8.01],
    ]);
  });
});
