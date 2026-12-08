import { position, spur, sichtbarBei, zeitraeume, Zeitraum } from './replay';

describe('Replay (AR-04)', () => {
  const z: Zeitraum[] = [
    { von: 0, bis: 600 },
    { von: 900, bis: 1200 },
  ];
  const punkte = [
    [10, 47, 8],
    [70, 47.01, 8.01],
    [400, 47.02, 8.02],
    [950, 47.1, 8.1],
  ];

  it('interpoliert zwischen zwei nahen Meldungen', () => {
    const p = position(punkte, 40, z)!;
    expect(p[0]).toBeCloseTo(47.005, 6);
    expect(p[1]).toBeCloseTo(8.005, 6);
  });

  it('interpoliert nicht über Lücken über 120 s', () => {
    expect(position(punkte, 200, z)).toEqual([47.01, 8.01]);
  });

  it('zeigt in Pausen und vor der ersten Meldung keine Position', () => {
    expect(position(punkte, 5, z)).toBeNull();
    expect(position(punkte, 700, z)).toBeNull();
    expect(position(punkte, 920, z)).toBeNull();
    expect(position(punkte, 1000, z)).toEqual([47.1, 8.1]);
  });

  it('trennt Spuren an Lücken und Pausen und kürzt nach Länge', () => {
    expect(spur(punkte, 1000, z, null).length).toBe(2);
    expect(spur(punkte, 60, z, null)[0].length).toBe(2);
    expect(spur(punkte, 500, z, 0)).toEqual([]);
    expect(spur(punkte, 80, z, 1)[0][0]).toEqual([47.01, 8.01]);
  });

  it('rechnet Zeiträume und Sichtbarkeit ab Beginn', () => {
    const b = '2026-12-08T10:00:00Z';
    expect(
      zeitraeume([{ von: '2026-12-08T10:01:00Z', bis: null }], b, '2026-12-08T10:05:00Z'),
    ).toEqual([{ von: 60, bis: 300 }]);
    expect(sichtbarBei(30, b, '2026-12-08T10:00:20Z', '2026-12-08T10:00:40Z')).toBe(true);
    expect(sichtbarBei(40, b, '2026-12-08T10:00:20Z', '2026-12-08T10:00:40Z')).toBe(false);
  });
});
