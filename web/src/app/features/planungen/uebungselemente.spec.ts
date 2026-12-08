import { describe, expect, it } from 'vitest';
import { UebungselementDto } from '../../core/api/generiert/models/uebungselement-dto';
import { elementOrt, elementTitel } from './uebungselemente';
import {
  elementAnfrage,
  elementEntwurfAus,
  neuesElement,
  ortLesen,
} from './uebungselemente-verwaltung';

const element = (
  id: string,
  art: string,
  extra: Partial<UebungselementDto['daten']> = {},
): UebungselementDto => ({
  id,
  freigegeben: null,
  referenziert: false,
  daten: {
    art,
    breite: 47.1,
    laenge: 8.2,
    vorlauf: null,
    automatisch: null,
    meldung: null,
    bezugId: null,
    name: null,
    beschreibung: null,
    kuerzel: null,
    farbe: null,
    spezialrolleId: null,
    vorlageId: null,
    ...extra,
  },
});

describe('Übungselemente', () => {
  it('liest Koordinaten in verschiedenen Schreibweisen', () => {
    expect(ortLesen('47.3769, 8.5417')).toEqual([47.3769, 8.5417]);
    expect(ortLesen(' 47.1;8 ')).toEqual([47.1, 8]);
    expect(ortLesen('47.1 8.2')).toEqual([47.1, 8.2]);
    expect(ortLesen('Zürich')).toBeNull();
  });

  it('lässt Felder weg, die zur Art nicht passen', () => {
    const pls = elementAnfrage({
      ...neuesElement(),
      ort: '47.1, 8.2',
      vorlauf: '10',
      name: 'x',
      kuerzel: 'K',
      automatisch: '5',
    });
    expect(pls).toMatchObject({
      art: 'pls',
      breite: 47.1,
      laenge: 8.2,
      vorlauf: 10,
      automatisch: 5,
    });
    expect(pls.name).toBeNull();
    expect(pls.kuerzel).toBeNull();

    const weg = elementAnfrage({
      ...neuesElement(),
      art: 'extern_weg',
      ort: '1, 2',
      bezugId: 'e1',
    });
    expect(weg).toMatchObject({ breite: null, laenge: null, bezugId: 'e1', vorlauf: null });

    const sichtung = elementAnfrage({
      ...neuesElement(),
      art: 'sichtung',
      ort: '1, 2',
      bezugId: 'r1',
      name: 'nicht nötig',
    });
    expect(sichtung.name).toBeNull();
  });

  it('übernimmt ein bestehendes Element ins Formular', () => {
    const f = elementEntwurfAus(element('e', 'extern', { name: 'Polizei', automatisch: 0 }));
    expect(f).toMatchObject({
      id: 'e',
      art: 'extern',
      ort: '47.1, 8.2',
      name: 'Polizei',
      automatisch: '0',
    });
  });

  it('zeigt Titel und Standort mit Bezug', () => {
    const r = element('r', 'rettling', { name: 'Anna' });
    const s = element('s', 'sichtung', { bezugId: 'r' });
    const e = element('e', 'extern', { name: 'Polizei', breite: 46, laenge: 7 });
    const w = element('w', 'extern_weg', { bezugId: 'e', breite: null, laenge: null });
    const alle = [r, s, e, w];
    const t = (k: string) => k.split('.').pop() ?? k;
    expect(elementTitel(s, alle, t)).toBe('sichtung: Anna');
    expect(elementTitel(element('p', 'pls'), alle, t)).toBe('pls');
    expect(elementOrt(w, alle)).toEqual([46, 7]);
  });
});
