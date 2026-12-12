import { standortAbschnitte, zugeklappt, zuklappenMerken } from './markierungsliste';

describe('standortAbschnitte (MB-18)', () => {
  const k = [
    { id: 'boot', name: 'Boote', sortierung: 1 },
    { id: 'mag', name: 'Magazine', sortierung: 0, priorisiert: true },
  ];
  const s = (id: string, kategorieId: string | null, d: number, aktiv = true) => ({
    id,
    name: id,
    kategorieId,
    aktiv,
    d,
  });
  const liste = [
    s('b1', 'boot', 500),
    s('b2', 'boot', 20000),
    s('m1', 'mag', 30000),
    s('m2', 'mag', 0),
    s('x', null, 100),
    s('inaktiv', 'boot', 0, false),
  ];

  it('teilt in priorisiert, im und ausserhalb des Einsatzgebiets', () => {
    const a = standortAbschnitte(liste, k, (x) => x.d, 10000, 'Ohne');
    expect(a.map((x) => x.art)).toEqual(['prio', 'im', 'aus']);
    expect(a[0].gruppen[0].standorte.map((x) => x.id)).toEqual(['m2', 'm1']);
    expect(a[1].gruppen.map((g) => g.name)).toEqual(['Boote', 'Ohne']);
    expect(a[1].gruppen[0].standorte.map((x) => x.id)).toEqual(['b1']);
    expect(a[2].gruppen[0].standorte.map((x) => x.id)).toEqual(['b2']);
  });

  it('nimmt bei Distanz 0 nur Standorte im Suchgebiet', () => {
    const a = standortAbschnitte(liste, k, (x) => x.d, 0, 'Ohne');
    expect(a.find((x) => x.art === 'im')).toBeUndefined();
  });

  it('ohne Suchgebiet ein Abschnitt neben den priorisierten', () => {
    const a = standortAbschnitte(liste, k, null, 10000, 'Ohne');
    expect(a.map((x) => x.art)).toEqual(['prio', 'alle']);
  });

  it('merkt zugeklappte Gruppen auf dem Gerät, «Ausserhalb» anfangs zu', () => {
    localStorage.removeItem('sw_markierungen_zu');
    expect([...zugeklappt()]).toEqual(['aus']);
    zuklappenMerken(new Set(['pls']));
    expect([...zugeklappt()]).toEqual(['pls']);
  });
});
