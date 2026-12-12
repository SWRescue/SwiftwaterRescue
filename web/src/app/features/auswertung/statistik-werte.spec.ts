import { describe, expect, it } from 'vitest';
import { knopfUmschalten } from './einsicht-verwaltung';
import { dauer, grenzen, km, minuten, monatMax, personenCsv } from './statistik-werte';

describe('Statistik-Werte', () => {
  it('rechnet Zeiträume in Grenzen der Ortszeit um', () => {
    expect(grenzen({ art: 'gesamt' })).toEqual({});
    const j = grenzen({ art: 'jahr', jahr: 2026 });
    expect(new Date(j.von!).getTime()).toBe(new Date(2026, 0, 1).getTime());
    expect(new Date(j.bis!).getTime()).toBe(new Date(2027, 0, 1).getTime() - 1);
    const b = grenzen({ art: 'bereich', von: '2026-03-01', bis: '' });
    expect(new Date(b.von!).getTime()).toBe(new Date(2026, 2, 1).getTime());
    expect(b.bis).toBeUndefined();
  });

  it('formatiert Dauer, Minuten, Kilometer und Monatsmaximum', () => {
    expect(dauer(3900)).toBe('1:05');
    expect(dauer(null)).toBe('–');
    expect(minuten(90)).toBe('1.5');
    expect(minuten(undefined)).toBe('–');
    expect(km(12345)).toBe('12.3');
    expect(monatMax([])).toBe(1);
    expect(monatMax([{ monat: '2026-01', einsaetze: 2, uebungen: 3 }])).toBe(5);
  });

  it('schreibt CSV mit BOM, Strichpunkt und ohne Formeln', () => {
    const csv = personenCsv(
      [
        {
          kontoId: 'k1',
          name: '=SUMME(A1)',
          einsaetze: 2,
          uebungen: 1,
          sekunden: 7200,
          reaktionMittel: 120,
          meter: 1500,
          einrueckoptionen: [{ name: 'Direkt; Ort', anzahl: 2 }],
          suchgebiet: 1,
          fahrten: 2,
          fahrtMeter: 12300,
          eintreffMittel: 600,
          vorOrtSekunden: 3600,
          wassersekunden: 900,
        },
      ],
      ['Name', 'Einsätze'],
    );
    expect(csv.startsWith('﻿Name;Einsätze\r\n')).toBe(true);
    expect(csv).toContain(
      '\'=SUMME(A1);2;1;2:00;2.0;10.0;1:00;0:15;1;2;12.3;1.5;"Direkt; Ort (2)"',
    );
  });

  it('schaltet Knöpfe der Einsicht ohne Doppel um', () => {
    expect(knopfUmschalten(['log'], 'replay', true)).toEqual(['log', 'replay']);
    expect(knopfUmschalten(['log', 'replay'], 'log', true)).toEqual(['log', 'replay']);
    expect(knopfUmschalten(['log', 'replay'], 'log', false)).toEqual(['replay']);
  });
});
