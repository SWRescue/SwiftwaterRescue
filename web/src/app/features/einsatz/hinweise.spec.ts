import { ausbildungshinweise } from './hinweise';
import { MeineAusbildungDto } from '../../core/api/generiert/models/meine-ausbildung-dto';

function daten(staende: { id: string; stand: string; pflicht: boolean }[]): MeineAusbildungDto {
  return {
    faehigkeiten: staende.map((s) => ({ id: s.id, name: 'F-' + s.id })),
    person: {
      kontoId: 'k',
      eintraege: [],
      staende: staende.map((s) => ({
        faehigkeitId: s.id,
        stand: s.stand,
        pflicht: s.pflicht,
        ablauf: null,
        datum: null,
      })),
    },
  } as unknown as MeineAusbildungDto;
}

describe('ausbildungshinweise (AU-04)', () => {
  it('meldet Abgelaufenes, bald Ablaufendes und fehlende Pflicht', () => {
    const h = ausbildungshinweise(
      daten([
        { id: '1', stand: 'gueltig', pflicht: true },
        { id: '2', stand: 'abgelaufen', pflicht: false },
        { id: '3', stand: 'laeuft_bald_ab', pflicht: false },
        { id: '4', stand: 'fehlt', pflicht: true },
        { id: '5', stand: 'fehlt', pflicht: false },
      ]),
    );
    expect(h).toEqual([
      { name: 'F-2', stand: 'abgelaufen' },
      { name: 'F-3', stand: 'laeuft_bald_ab' },
      { name: 'F-4', stand: 'fehlt' },
    ]);
  });

  it('ohne Daten keine Hinweise', () => {
    expect(ausbildungshinweise(undefined)).toEqual([]);
  });
});
