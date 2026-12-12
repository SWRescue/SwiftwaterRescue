import { wasserzeitChips } from './sicherheitsstand';

describe('wasserzeitChips (WZT-05)', () => {
  const start = '2026-12-12T10:00:00Z';
  const t0 = Date.parse(start) / 1000;

  it('färbt gelb ab 75 % und rot ab 100 %', () => {
    const w = (kontoId: string) => ({ kontoId, start, richtwertS: 600, stufe: 0 });
    expect(wasserzeitChips([w('a')], t0 + 300).get('a')).toEqual({ text: '5:00', stufe: 0 });
    expect(wasserzeitChips([w('a')], t0 + 450).get('a')?.stufe).toBe(1);
    expect(wasserzeitChips([w('a')], t0 + 600).get('a')?.stufe).toBe(2);
  });

  it('übernimmt eine höhere Stufe des Servers', () => {
    const m = wasserzeitChips([{ kontoId: 'b', start, richtwertS: '600', stufe: '1' }], t0 + 10);
    expect(m.get('b')?.stufe).toBe(1);
  });
});
