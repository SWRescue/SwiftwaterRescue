import { describe, expect, it } from 'vitest';
import { netzAus, Suchgebiet } from '../lage/geo';
import {
  abschnitt,
  besetzung,
  entwurfAus,
  erreicht,
  konzeptAnfrage,
  neuerEntwurf,
  neuesElement,
  punkteLesen,
  rechteckUm,
  reihenfolge,
  trifft,
} from './konzepte';

const B = 47.4;
/** Gerader Fluss nach Süden, 20 Punkte zu je ca. 111 m. */
const netz = netzAus(
  [
    {
      id: 1,
      knoten: Array.from({ length: 21 }, (_, i) => i + 1),
      punkte: Array.from({ length: 21 }, (_, i) => [B - i * 0.001, 8.1]),
    },
  ],
  0,
);

describe('Einsatzkonzepte', () => {
  it('liest Koordinaten je Zeile und lehnt ungültige ab', () => {
    expect(punkteLesen('47.1, 8.2\n\n47.2 8.3')).toEqual([
      [47.1, 8.2],
      [47.2, 8.3],
    ]);
    expect(punkteLesen('47.1')).toBeNull();
    expect(punkteLesen('95, 8')).toBeNull();
    expect(punkteLesen('')).toEqual([]);
  });

  it('baut die Anfrage je Geltung und hält Entwurf und Anfrage gleich', () => {
    const f = {
      ...neuerEntwurf(),
      name: ' Reuss ',
      bereich: '47.1, 8.1\n47.2, 8.1\n47.2, 8.2',
      elemente: [{ ...neuesElement('posten'), name: 'Posten 1', punkte: '47.15, 8.15' }],
    };
    const a = konzeptAnfrage(f)!;
    expect(a.name).toBe('Reuss');
    expect(a.bereich).toHaveLength(3);
    expect(a.linien).toBeNull();
    expect(a.elemente![0].punkte).toEqual([[47.15, 8.15]]);
    const z = entwurfAus(a, 'k');
    expect(z.id).toBe('k');
    expect(z.elemente[0].punkte).toBe('47.15, 8.15');

    expect(konzeptAnfrage({ ...f, geltung: 'gewaesser', a: '47.1, 8.1' })).toBeNull();
    expect(konzeptAnfrage({ ...f, elemente: [{ ...f.elemente[0], punkte: 'x' }] })).toBeNull();
  });

  it('berechnet den Abschnitt A–B entlang des Gewässers', () => {
    const a = { lat: B - 0.002, lon: 8.1001 };
    const b = { lat: B - 0.012, lon: 8.0999 };
    const r = abschnitt(netz, a, b)!;
    expect(r.km).toBeCloseTo(1.11, 1);
    expect(r.linien[0].length).toBeGreaterThan(5);
    const [s, w, n, o] = rechteckUm(a, b, 1000);
    expect(s).toBeLessThan(b.lat);
    expect(n).toBeGreaterThan(a.lat);
    expect(w).toBeLessThan(8.0999);
    expect(o).toBeGreaterThan(8.1001);
  });

  it('prüft Geltungsbereich und Anschluss', () => {
    const k = {
      geltung: 'gewaesser',
      bereich: [],
      linien: [
        [
          [B - 0.01, 8.1],
          [B - 0.02, 8.1],
        ],
      ],
      puffer: 100,
    };
    expect(trifft(k, { lat: B - 0.015, lon: 8.1005 })).toBe(true);
    expect(trifft(k, { lat: B, lon: 8.1 })).toBe(false);
    const s = (bis: number): Suchgebiet => ({
      teile: [
        {
          schluessel: 'q',
          quelle: { lat: B, lon: 8.1 } as Suchgebiet['teile'][number]['quelle'],
          drift: 0,
          flaechen: [],
          linien: [Array.from({ length: bis }, (_, i) => ({ lat: B - i * 0.001, lon: 8.1 }))],
          kreis: null,
          grund: null,
          laenge: 0,
          ende: null,
        },
      ],
      abdeckung: new Map(),
      eta: () => null,
    });
    expect(erreicht(s(5), k)).toBe(false);
    expect(erreicht(s(12), k)).toBe(true);
  });

  it('meldet, wer einen Posten besetzt', () => {
    const mk = {
      konzeptId: 'k',
      auftragRolleId: 'r',
      form: 'Punkt',
      punkte: [[B, 8.1]],
    };
    const kraefte = [
      { name: 'Nah', spezialrolleId: 'r', breite: B + 0.0005, laenge: 8.1 },
      { name: 'Weit', spezialrolleId: 'r', breite: B + 0.01, laenge: 8.1 },
      { name: 'Andere', spezialrolleId: 'x', breite: B, laenge: 8.1 },
    ];
    expect(besetzung(mk, kraefte)).toEqual(['Nah']);
    expect(besetzung({ ...mk, auftragRolleId: null }, kraefte)).toBeNull();
  });

  it('ordnet Vorschläge vor geladenen und passenden', () => {
    const r = reihenfolge([
      { zustand: 'passend', trifft: false },
      { zustand: 'geladen', trifft: true },
      { zustand: 'passend', trifft: true },
      { zustand: 'vorschlag', trifft: true },
    ]);
    expect(r.map((x) => x.zustand + x.trifft)).toEqual([
      'vorschlagtrue',
      'geladentrue',
      'passendtrue',
      'passendfalse',
    ]);
  });
});
