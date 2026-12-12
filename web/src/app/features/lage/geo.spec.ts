import { describe, expect, it } from 'vitest';
import {
  gms,
  lv95,
  lv95Text,
  absucheZusammenfassung,
  abdeckungRechnen,
  abschnitte,
  distanz,
  fangen,
  flussgebiet,
  flussweg,
  graph,
  imSuchgebiet,
  netzAus,
  netzRadius,
  suchgebiet,
  Quelle,
} from './geo';

// Fluss von West nach Ost auf 47° N, Punkte alle 0,001° (rund 76 m); bei Knoten 100 zweigt ein Arm nach Süden ab
const BREITE = 47;
const haupt = {
  id: 1,
  knoten: Array.from({ length: 201 }, (_, i) => i),
  punkte: Array.from({ length: 201 }, (_, i) => [BREITE, 8 + i * 0.001]),
};
const arm = {
  id: 2,
  knoten: [100, ...Array.from({ length: 20 }, (_, i) => 1000 + i)],
  punkte: [[BREITE, 8.1], ...Array.from({ length: 20 }, (_, i) => [BREITE - (i + 1) * 0.001, 8.1])],
};
const netz = () => netzAus([haupt, arm], 10_000);
const pls = { lat: BREITE, lon: 8 };

describe('Suchgebiet entlang des Gewässers', () => {
  it('folgt dem Fluss über die Driftdistanz', () => {
    const g = flussgebiet(netz(), pls, 1000, [], []);
    expect(g).not.toBeNull();
    expect(g!.laenge).toBeCloseTo(1000, 0);
    expect(g!.linien.length).toBe(1);
    expect(g!.flaechen[0].length).toBe(g!.linien[0].length * 2);
    expect(g!.ende).toBeNull();
  });

  it('nimmt an Verzweigungen alle Arme mit', () => {
    const g = flussgebiet(netz(), pls, 9000, [], []);
    expect(g!.linien.length).toBe(2);
  });

  it('endet am Posten und an einer Flusssperre', () => {
    const posten = [
      { lat: BREITE + 0.0003, lon: 8.007, ende: { art: 'posten' as const, name: 'Brücke' } },
    ];
    const g = flussgebiet(netz(), pls, 5000, posten, []);
    expect(g!.ende).toEqual({ art: 'posten', name: 'Brücke' });
    expect(g!.laenge).toBeLessThan(600);

    const sperre = {
      lat: BREITE,
      lon: 8.0035,
      name: 'Wehr',
      punkte: [
        [BREITE + 0.001, 8.0035],
        [BREITE - 0.001, 8.0035],
      ],
      linie: true,
    };
    const s = flussgebiet(netz(), pls, 5000, [], [sperre]);
    expect(s!.ende).toEqual({ art: 'sperre', name: 'Wehr' });
    expect(s!.laenge).toBeCloseTo(distanz(pls, { lat: BREITE, lon: 8.0035 }), -1);
  });

  it('liefert null fern vom Gewässer', () => {
    expect(flussgebiet(netz(), { lat: 47.1, lon: 8 }, 1000, [], [])).toBeNull();
  });

  it('rechnet mehrere PLS, Kreise beim Laden und die ETA', () => {
    const q: Quelle = { ...pls, zeit: 1000, namen: ['Anna'] };
    const fern: Quelle = { lat: 46, lon: 7, zeit: 1000, namen: [] };
    const n = netz();
    const s = suchgebiet([q, fern], 1, 2000, [], [], (x) => (x === q ? n : 'laedt'));
    expect(s.teile[0].laenge).toBeCloseTo(1000, 0);
    expect(s.teile[1].grund).toBe('laedt');
    expect(s.teile[1].kreis?.r).toBe(1000);
    expect(imSuchgebiet(s, { lat: BREITE + 0.0001, lon: 8.005 })).toBe(true);
    expect(s.eta({ lat: BREITE, lon: 8.005 })).toBe('drinnen');
    const eta = s.eta({ lat: BREITE, lon: 8.03 });
    expect(eta).not.toBe('drinnen');
    const e = eta as { zeit: number; d: number };
    expect(e.zeit).toBeCloseTo(1000 + distanz(pls, { lat: BREITE, lon: 8.03 }), -1);
    expect(s.eta({ lat: BREITE - 0.02, lon: 7.99 })).toBeNull();
  });

  it('meldet einen PLS in der Zukunft', () => {
    const s = suchgebiet([{ ...pls, zeit: 3000, namen: [] }], 1, 2000, [], [], () => netz());
    expect(s.teile[0].grund).toBe('zukunft');
  });

  it('rundet den Radius des Gewässernetzes auf', () => {
    expect(netzRadius(100)).toBe(5000);
    expect(netzRadius(10_100)).toBe(14_000);
    expect(netzRadius(50_000)).toBe(30_000);
  });
});

describe('Abgesuchte Strecken', () => {
  it('teilt das Suchgebiet in Abschnitte und rechnet die Abdeckung', () => {
    const s = suchgebiet([{ ...pls, zeit: 0, namen: [] }], 1, 1000, [], [], () => netz());
    const segs = abschnitte(s.abdeckung);
    expect(segs.length).toBe(20);
    expect(segs[0].next).toContain('1:1');

    abdeckungRechnen(
      segs,
      {
        punkte: [{ lat: BREITE + 0.0002, lon: 8.0005, zeit: 500, konto: 'a' }],
        abschnitte: new Map([['1:5', { zeit: 600, abgesucht: true, konto: 'b' }]]),
      },
      0,
    );
    const by = new Map(segs.map((x) => [x.k, x]));
    expect(by.get('1:0')!.at).toBe(500);
    expect(by.get('1:5')!.vonHand).toBe(true);
    expect(by.get('1:9')!.at).toBeNull();
    expect(by.get('1:1')!.at).toBe(500); // der Punkt liegt in Sichtweite zweier Abschnitte
    expect(absucheZusammenfassung(segs)!.prozent).toBe(15);
  });

  it('setzt mit «zurücksetzen» ältere Meldungen aus', () => {
    const s = suchgebiet([{ ...pls, zeit: 0, namen: [] }], 1, 200, [], [], () => netz());
    const segs = abdeckungRechnen(
      abschnitte(s.abdeckung),
      {
        punkte: [{ lat: BREITE, lon: 8.0002, zeit: 100, konto: null }],
        abschnitte: new Map([['1:0', { zeit: 150, abgesucht: false, konto: null }]]),
      },
      0,
    );
    expect(segs[0].at).toBeNull();
  });
});

describe('Flussdistanz', () => {
  it('misst entlang des Gewässers und nur flussabwärts', () => {
    const g = graph(netz());
    const a = fangen(g, { lat: BREITE + 0.0002, lon: 8.0105 })!;
    const b = fangen(g, { lat: BREITE - 0.0002, lon: 8.0505 })!;
    const w = flussweg(g, a, b, true)!;
    expect(w.d).toBeCloseTo(
      distanz({ lat: BREITE, lon: 8.0105 }, { lat: BREITE, lon: 8.0505 }),
      -1,
    );
    expect(flussweg(g, b, a, true)).toBeNull();
    expect(flussweg(g, b, a, false)!.d).toBeCloseTo(w.d, 3);
  });
});

describe('Koordinaten (EK-04)', () => {
  it('rechnet WGS84 in LV95 um', () => {
    // Referenzpunkt von swisstopo: alte Sternwarte Bern
    const { e, n } = lv95({ lat: 46.9510811, lon: 7.4386372 });
    expect(Math.abs(e - 2600000)).toBeLessThan(3);
    expect(Math.abs(n - 1200000)).toBeLessThan(3);
    expect(lv95Text({ lat: 46.9510811, lon: 7.4386372 })).toMatch(/^2 600 00\d \/ 1 200 00\d$/);
  });

  it('schreibt Grad, Minuten und Sekunden', () => {
    expect(gms({ lat: 47.5, lon: -8.25 })).toBe('47° 30′ 0.0″ N, 8° 15′ 0.0″ W');
  });
});
