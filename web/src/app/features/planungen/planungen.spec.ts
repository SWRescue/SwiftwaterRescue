import { describe, expect, it } from 'vitest';
import { PlanungDto } from '../../core/api/generiert/models/planung-dto';
import {
  entwurfAus,
  neuerEntwurf,
  partnerGewaehlt,
  partnerUmschalten,
  planungAnfrage,
} from './planungen-verwaltung';
import { farbe } from './uebungsplan';

describe('Planungen', () => {
  it('schaltet Gruppen und Übungsleitung der Partner um und entfernt leere Einträge', () => {
    let liste = partnerUmschalten([], 'p1', 'gruppen', 'g1');
    liste = partnerUmschalten(liste, 'p1', 'leitung', 'k1');
    expect(liste).toEqual([{ partnerId: 'p1', gruppen: ['g1'], leitung: ['k1'] }]);
    expect(partnerGewaehlt(liste, 'p1', 'leitung', 'k1')).toBe(true);
    expect(partnerGewaehlt(liste, 'p2', 'gruppen', 'g1')).toBe(false);
    liste = partnerUmschalten(liste, 'p1', 'gruppen', 'g1');
    liste = partnerUmschalten(liste, 'p1', 'leitung', 'k1');
    expect(liste).toEqual([]);
    expect(planungAnfrage({ ...neuerEntwurf('typ'), partner: liste }).partner).toEqual([]);
  });

  it('lässt ohne Übungsplan die Anmeldung weg und nimmt die Leitung aus dem Aufgebot', () => {
    const f = {
      ...neuerEntwurf('typ'),
      titel: ' Nachtübung ',
      meldung: 'Besammlung',
      uebungsleitung: ['a'],
      personen: ['a', 'b'],
      anmeldungAn: true,
      angemeldeteAufbieten: true,
      anmeldeschluss: '2026-12-10T18:00',
    };
    const a = planungAnfrage(f);
    expect(a.titel).toBe('Nachtübung');
    expect(a.personen).toEqual(['b']);
    expect(a.anmeldungAn).toBe(false);
    expect(a.angemeldeteAufbieten).toBe(false);
    expect(a.anmeldeschluss).toBeNull();
  });

  it('übernimmt mit Übungsplan Zeiten und Anmeldegruppen', () => {
    const a = planungAnfrage({
      ...neuerEntwurf('typ'),
      alle: true,
      gruppen: ['g1'],
      imPlan: true,
      beginn: '2026-12-11T19:00',
      anmeldungAn: true,
      anmeldungFuerAlle: false,
      anmeldungGruppen: ['g2'],
    });
    expect(a.gruppen).toEqual([]);
    expect(a.anmeldungGruppen).toEqual(['g2']);
    expect(a.beginn).toBe(new Date('2026-12-11T19:00').toISOString());
  });

  it('liest eine Planung in den Entwurf', () => {
    const p: PlanungDto = {
      id: 'p',
      typname: 'Übung',
      einsatzId: null,
      gestartet: null,
      laeuft: false,
      anmeldungen: [],
      daten: {
        ...planungAnfrage(neuerEntwurf('typ')),
        titel: 'A',
        uebungsleitung: ['x'],
        beginn: null,
      },
    };
    const f = entwurfAus(p);
    expect(f.id).toBe('p');
    expect(f.uebungsleitung).toEqual(['x']);
    expect(f.beginn).toBe('');
  });

  it('lässt nur Hex-Farben zu', () => {
    expect(farbe('#1d7fd1')).toBe('#1d7fd1');
    expect(farbe('red;background:url(x)')).toBe('#888888');
  });
});
