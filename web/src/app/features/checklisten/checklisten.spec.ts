import { describe, expect, it } from 'vitest';
import { SpezialrolleDto } from '../../core/api/generiert/models/spezialrolle-dto';
import { ChecklistenlaufDto } from '../../core/api/generiert/models/checklistenlauf-dto';
import { fortschritt } from './checklisten-ausfuellen';
import { anfrage, rollenNachKategorie, umschalten, verschieben } from './checklisten-verwaltung';
import { nachEinsatz } from './meine-checklisten';

function rolle(id: string, kategorie: string, aktiv = true): SpezialrolleDto {
  return {
    id,
    name: id,
    kategorie,
    aktiv,
    farbe: '#000000',
    funkSenden: false,
    leitung: false,
    nachrichtenSenden: false,
    posten: false,
  };
}

function lauf(id: string, werte: (string | null)[]): ChecklistenlaufDto {
  return {
    checklisteId: id,
    name: id,
    beschreibung: null,
    zeitpunkt: 'ende',
    begonnen: false,
    erledigt: null,
    erledigtVon: null,
    punkte: werte.map((wert, i) => ({
      id: `p${i}`,
      text: `P${i}`,
      art: 'haken',
      wert,
      zeit: null,
      maengel: [],
    })),
  };
}

describe('Checklisten verwalten', () => {
  it('schaltet Werte um und verschiebt nur innerhalb der Liste', () => {
    expect(umschalten(['a'], 'b')).toEqual(['a', 'b']);
    expect(umschalten(['a', 'b'], 'a')).toEqual(['b']);
    expect(verschieben([1, 2, 3], 0, 1)).toEqual([2, 1, 3]);
    const l = [1, 2];
    expect(verschieben(l, 0, -1)).toBe(l);
  });

  it('zeigt Spezialrollen der Kategorien der gewählten Einsatztypen, gewählte immer', () => {
    const rollen = [rolle('a', 'Primaer'), rolle('b', 'Sekundaer'), rolle('c', 'Sekundaer', false)];
    expect(
      rollenNachKategorie(rollen, null, []).map((g) => [g.kategorie, g.rollen.map((r) => r.id)]),
    ).toEqual([
      ['Primaer', ['a']],
      ['Sekundaer', ['b']],
    ]);
    expect(
      rollenNachKategorie(rollen, ['Primaer'], ['c']).map((g) => g.rollen.map((r) => r.id)),
    ).toEqual([['a'], ['c']]);
  });

  it('baut die Anfrage ohne leere Punkte und ohne Rollen bei «alle»', () => {
    const a = anfrage({
      id: null,
      name: ' Material ',
      beschreibung: ' ',
      punkte: [
        { id: null, text: ' Helm ', art: 'haken' },
        { id: null, text: '', art: 'text' },
      ],
      einsatztypen: [],
      ziel: 'alle',
      rollen: ['x'],
      zeitpunkt: 'ende',
      aktiv: true,
    });
    expect(a.name).toBe('Material');
    expect(a.beschreibung).toBeNull();
    expect(a.punkte).toEqual([{ id: null, text: 'Helm', art: 'haken' }]);
    expect(a.rollen).toEqual([]);
  });
});

describe('Checklisten ausfüllen', () => {
  it('zählt ausgefüllte Punkte', () => {
    expect(fortschritt(lauf('a', ['1', '', null, '3']))).toEqual({ erledigt: 2, gesamt: 4 });
  });

  it('gruppiert offene Listen nach Einsatz', () => {
    const e = { typname: 'Einsatz', meldung: 'M', beendet: '2026-12-01T10:00:00Z' };
    const g = nachEinsatz([
      { einsatzId: 'e1', ...e, liste: lauf('a', []) },
      { einsatzId: 'e2', ...e, liste: lauf('b', []) },
      { einsatzId: 'e1', ...e, liste: lauf('c', []) },
    ]);
    expect(g.map((x) => [x.einsatzId, x.listen.map((l) => l.checklisteId)])).toEqual([
      ['e1', ['a', 'c']],
      ['e2', ['b']],
    ]);
  });
});
