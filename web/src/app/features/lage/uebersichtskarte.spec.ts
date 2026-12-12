import { FesterStandortDto } from '../../core/api/generiert/models/fester-standort-dto';
import { StandortkategorieDto } from '../../core/api/generiert/models/standortkategorie-dto';
import { nachKategorie, naviZiele } from './uebersichtskarte';

function standort(
  id: string,
  kategorieId: string | null,
  extra: Partial<FesterStandortDto> = {},
): FesterStandortDto {
  return {
    id,
    name: id,
    kategorieId,
    aktiv: true,
    breite: 47,
    laenge: 8,
    navigation: [],
    sortierung: null,
    ...extra,
  } as unknown as FesterStandortDto;
}

const kategorie = (id: string, sortierung: number) =>
  ({ id, name: id, sortierung, eingeblendet: true }) as StandortkategorieDto;

describe('nachKategorie (MB-05)', () => {
  it('ordnet nach Kategorie wie in der Verwaltung, ohne Kategorie zuletzt, nur aktive', () => {
    const g = nachKategorie(
      [
        standort('a', null),
        standort('b', 'k2'),
        standort('c', 'k1'),
        standort('d', 'k1', { aktiv: false }),
        standort('e', 'weg'),
      ],
      [kategorie('k2', 2), kategorie('k1', 1)],
      '–',
    );
    expect(g.map((x) => x.id)).toEqual(['k1', 'k2', '']);
    expect(g[0].standorte.map((s) => s.id)).toEqual(['c']);
    expect(g[2].standorte.map((s) => s.id)).toEqual(['a', 'e']);
  });
});

describe('naviZiele (MB-15)', () => {
  it('führt ohne Navigationspunkt zum Standort selbst', () => {
    expect(naviZiele(standort('a', null), null)).toEqual([
      { notiz: null, ziel: { lat: 47, lon: 8 }, meter: null },
    ]);
  });

  it('sortiert Navigationspunkte nach Luftlinie vom eigenen Standort', () => {
    const s = standort('a', null, {
      navigation: [
        { breite: 47.1, laenge: 8, notiz: 'weit' },
        { breite: 47.001, laenge: 8, notiz: 'nah' },
      ],
    } as Partial<FesterStandortDto>);
    const z = naviZiele(s, { lat: 47, lon: 8 });
    expect(z.map((x) => x.notiz)).toEqual(['nah', 'weit']);
    expect(z[0].meter).toBeLessThan(200);
  });
});
