import { describe, expect, it } from 'vitest';
import { EinsatzLageDto } from '../../core/api/generiert/models/einsatz-lage-dto';
import { FesteStandorteDto } from '../../core/api/generiert/models/feste-standorte-dto';
import { LagebildDto } from '../../core/api/generiert/models/lagebild-dto';
import { posten, quellen, rettlingName, sperren } from './quellen';

const ZEIT = '2026-12-08T10:00:00Z';
const pls = { breite: 47, laenge: 8, zeit: ZEIT, alarmzeit: false };

function lage(teil: Partial<EinsatzLageDto>): EinsatzLageDto {
  return { rettlinge: [], einsatzkraefte: [], externe: [], spezialrollen: [], ...teil } as never;
}

function bild(teil: Partial<LagebildDto>): LagebildDto {
  return { pls: null, rettlingPls: [], flusssperren: null, ...teil } as never;
}

const rettling = (id: string, nummer: number, stand = 'Vermisst', name: string | null = null) =>
  ({ id, nummer, stand, name }) as never;

describe('quellen', () => {
  it('nimmt ohne Rettlinge den PLS des Einsatzes', () => {
    expect(quellen(lage({}), bild({ pls }), '?')).toEqual([
      { lat: 47, lon: 8, zeit: Date.parse(ZEIT) / 1000, namen: [] },
    ]);
  });

  it('fasst Rettlinge am gleichen PLS zusammen und überspringt gefundene', () => {
    const l = lage({
      rettlinge: [
        rettling('a', 1),
        rettling('b', 2, 'Vermisst', 'Eva'),
        rettling('c', 3, 'Gerettet'),
      ],
    });
    const q = quellen(l, bild({ pls }), 'Rettling');
    expect(q).toHaveLength(1);
    expect(q[0].namen).toEqual(['Rettling 1', 'Eva']);
  });

  it('nimmt den eigenen PLS eines Rettlings', () => {
    const l = lage({ rettlinge: [rettling('a', 1), rettling('b', 2)] });
    const eigen = { rettlingId: 'b', breite: 47.1, laenge: 8.1, zeit: ZEIT, alarmzeit: false };
    const q = quellen(l, bild({ pls, rettlingPls: [eigen] as never }), 'R');
    expect(q.map((x) => [x.lat, x.namen])).toEqual([
      [47, ['R 1']],
      [47.1, ['R 2']],
    ]);
  });

  it('liefert ohne PLS nichts', () => {
    expect(quellen(lage({ rettlinge: [rettling('a', 1)] }), bild({}), 'R')).toEqual([]);
  });
});

describe('rettlingName', () => {
  it('nimmt den Namen, sonst die Nummer', () => {
    expect(rettlingName({ name: ' Eva ', nummer: 1 }, 'R')).toBe('Eva');
    expect(rettlingName({ name: null, nummer: 4 }, 'R')).toBe('R 4');
  });
});

describe('posten', () => {
  it('nimmt Einsatzkräfte und Externe mit Spezialrolle «Posten» und Standort', () => {
    const l = lage({
      spezialrollen: [
        { id: 'p', posten: true },
        { id: 'x', posten: false },
      ] as never,
      einsatzkraefte: [
        { name: 'Anna', spezialrolleId: 'p', breite: 47, laenge: 8 },
        { name: 'Ben', spezialrolleId: 'p', breite: null, laenge: null },
        { name: 'Cem', spezialrolleId: 'x', breite: 47, laenge: 8 },
      ] as never,
      externe: [{ name: 'Polizei', spezialrolleId: 'p', breite: 46, laenge: 7 }] as never,
    });
    expect(posten(l).map((p) => p.ende.name)).toEqual(['Anna', 'Polizei']);
  });
});

describe('sperren', () => {
  const fest = {
    kategorien: [],
    eigenschaften: [
      { id: 'sp', wirkung: 'Sperre', aktiv: true },
      { id: 'an', wirkung: 'Anzeige', aktiv: true },
    ],
    standorte: [
      {
        id: 'w1',
        name: 'Wehr',
        aktiv: true,
        eigenschaften: ['sp'],
        form: 'Punkt',
        breite: 47,
        laenge: 8,
        punkte: [],
      },
      {
        id: 'w2',
        name: 'Brücke',
        aktiv: true,
        eigenschaften: ['an'],
        form: 'Punkt',
        breite: 47,
        laenge: 8,
        punkte: [],
      },
      {
        id: 'w3',
        name: 'Rechen',
        aktiv: true,
        eigenschaften: ['sp'],
        form: 'Linie',
        breite: 47,
        laenge: 8,
        punkte: [
          [47, 8],
          [47.001, 8.001],
        ],
      },
    ],
  } as unknown as FesteStandorteDto;

  it('nimmt Standorte mit Wirkung «Sperre», ausser einzeln ausgenommene', () => {
    const s = sperren(bild({ flusssperren: { an: true, aus: ['w1'] } as never }), fest);
    expect(s).toEqual([
      {
        lat: 47,
        lon: 8,
        name: 'Rechen',
        punkte: [
          [47, 8],
          [47.001, 8.001],
        ],
        linie: true,
      },
    ]);
  });

  it('liefert nichts, wenn die Flusssperren aus sind', () => {
    expect(sperren(bild({ flusssperren: { an: false, aus: [] } as never }), fest)).toEqual([]);
  });
});
