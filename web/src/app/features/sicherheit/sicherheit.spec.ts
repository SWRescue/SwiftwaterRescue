import { describe, expect, it } from 'vitest';
import { uhr } from './sicherheitsstand';
import { zahlen } from '../sicherheit-verwaltung/sicherheit-einstellungen';
import { stationText } from '../umwelt/pegel';
import { logWerte } from '../einsatz/einsatz';

describe('Sicherheit', () => {
  it('zeigt Zeiten als Uhr', () => {
    expect(uhr(0)).toBe('0:00');
    expect(uhr(65.9)).toBe('1:05');
    expect(uhr(3725)).toBe('1:02:05');
    expect(uhr(-3)).toBe('0:00');
  });

  it('liest Zahlenlisten', () => {
    expect(zahlen('5; 10;15 20')).toEqual([5, 10, 15, 20]);
    expect(zahlen('2,5')).toEqual([2.5]);
    expect(zahlen('5; x')).toBeNull();
    expect(zahlen('')).toEqual([]);
  });

  it('fasst Messwerte zusammen', () => {
    const t = (k: string, p?: Record<string, unknown>) => `${k}${p ? JSON.stringify(p) : ''}`;
    const leer = {
      abfluss: null,
      pegel: null,
      pegelMeereshoehe: null,
      temperatur: null,
      gefahrenstufe: null,
    };
    expect(stationText(leer, t)).toBe('umwelt.keine_werte');
    expect(stationText({ ...leer, abfluss: '12.34', pegel: 1.5, gefahrenstufe: 2 }, t)).toBe(
      'umwelt.abfluss{"wert":"12.3"} · umwelt.pegel_m{"wert":"1.50"} · umwelt.gefahrenstufe{"stufe":2}',
    );
    expect(stationText({ ...leer, pegel: 1.5, pegelMeereshoehe: 432.1 }, t)).toBe(
      'umwelt.pegel_mum{"wert":"432.10"}',
    );
  });

  it('übersetzt Schlüssel im Einsatzlog', () => {
    const w = logWerte(
      { daten: { person: 'Anna', kaelteschutz: 'wet', grund: 'rolle' } },
      (k) => `[${k}]`,
    );
    expect(w).toEqual({
      person: 'Anna',
      kaelteschutz: '[sicherheit.schutz.wet]',
      grund: '[sicherheit.grund.rolle]',
    });
  });
});
