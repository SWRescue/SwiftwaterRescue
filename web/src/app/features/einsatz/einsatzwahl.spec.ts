import { angezeigterEinsatz, einsatzMerken, gemerkterEinsatz } from './einsatzwahl';

describe('angezeigterEinsatz (EI-35)', () => {
  const e = (id: string, zeit: string, teilnehmend = false, beendet: string | null = null) => ({
    id,
    alarmzeit: zeit,
    teilnehmend,
    beendet,
  });
  const liste = [
    e('a', '2026-12-01T10:00:00Z', true),
    e('b', '2026-12-01T12:00:00Z'),
    e('c', '2026-12-01T13:00:00Z', false, '2026-12-01T14:00:00Z'),
  ];

  it('nimmt die gemerkte Wahl, solange der Einsatz läuft', () => {
    expect(angezeigterEinsatz(liste, 'b')?.id).toBe('b');
    expect(angezeigterEinsatz(liste, 'c')?.id).toBe('a');
  });

  it('nimmt sonst den Einsatz mit Teilnahme, dann den neusten', () => {
    expect(angezeigterEinsatz(liste, null)?.id).toBe('a');
    expect(angezeigterEinsatz([liste[1], e('d', '2026-12-01T15:00:00Z')], null)?.id).toBe('d');
    expect(angezeigterEinsatz([], null)).toBeNull();
  });

  it('merkt die Wahl je Organisation', () => {
    einsatzMerken('org1', 'x');
    expect(gemerkterEinsatz('org1')).toBe('x');
    expect(gemerkterEinsatz('org2')).toBeNull();
    einsatzMerken('org1', null);
    expect(gemerkterEinsatz('org1')).toBeNull();
  });
});
