import { RettlingDto } from '../../core/api/generiert/models/rettling-dto';
import { RETTLING_STAENDE, rettlingeNachStand } from './einsatz';

function rettling(nummer: number, stand: string): RettlingDto {
  return { id: `r${nummer}`, nummer, stand } as unknown as RettlingDto;
}

describe('rettlingeNachStand (RE-03)', () => {
  it('gruppiert in der Reihenfolge Vermisst, Standort bekannt, Gerettet', () => {
    const gruppen = rettlingeNachStand([
      rettling(1, 'Gerettet'),
      rettling(2, 'Vermisst'),
      rettling(3, 'StandortBekannt'),
      rettling(4, 'Vermisst'),
    ]);
    expect(gruppen.map((g) => g.stand)).toEqual([...RETTLING_STAENDE]);
    expect(gruppen[0].liste.map((r) => r.nummer)).toEqual([2, 4]);
  });

  it('lässt leere Gruppen weg', () => {
    const gruppen = rettlingeNachStand([rettling(1, 'Gerettet')]);
    expect(gruppen).toEqual([{ stand: 'Gerettet', liste: [rettling(1, 'Gerettet')] }]);
  });

  it('liefert ohne Rettlinge keine Gruppe', () => {
    expect(rettlingeNachStand([])).toEqual([]);
  });
});
