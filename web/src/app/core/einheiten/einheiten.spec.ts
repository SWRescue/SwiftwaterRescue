import { alsEinheit, geschwindigkeitText, nachMs, vonMs } from './einheiten';

describe('Einheiten (KO-09)', () => {
  it('erkennt gültige Einheiten', () => {
    expect(alsEinheit('ms')).toBe('ms');
    expect(alsEinheit('beide')).toBe('beide');
    expect(alsEinheit('mph')).toBeNull();
    expect(alsEinheit(null)).toBeNull();
  });

  it('zeigt Geschwindigkeiten in der gewählten Einheit', () => {
    expect(geschwindigkeitText(2, 'ms')).toBe('2 m/s');
    expect(geschwindigkeitText(2, 'kmh')).toBe('7.2 km/h');
    expect(geschwindigkeitText(2, 'beide')).toBe('2 m/s (7.2 km/h)');
    expect(geschwindigkeitText(2, 'kmh', 'fr')).toBe('7,2 km/h');
    expect(geschwindigkeitText(null, 'ms')).toBe('–');
  });

  it('rechnet Eingaben um', () => {
    expect(nachMs(7.2, 'kmh')).toBeCloseTo(2);
    expect(nachMs(2, 'beide')).toBe(2);
    expect(vonMs(2, 'kmh')).toBeCloseTo(7.2);
    expect(vonMs(2, 'ms')).toBe(2);
  });
});
