import { describe, expect, it } from 'vitest';
import { dauer, gastAdresse } from '../funk/funk';
import { uhrzeitMinuten, uhrzeitText } from './erreichbarkeit';
import { liste } from './konnektivitaet';

describe('Funk-Hilfen', () => {
  it('zeigt die Dauer als Minuten und Sekunden', () => {
    expect(dauer(0)).toBe('0:00');
    expect(dauer(65_400)).toBe('1:05');
    expect(dauer('9600')).toBe('0:10');
  });

  it('baut die Adresse der Gastseite', () => {
    expect(gastAdresse('sar', 'abc')).toBe(`${location.origin}/gast/funk/sar/abc`);
  });
});

describe('Uhrzeit des Probealarms', () => {
  it('wandelt Minuten und Text hin und zurück', () => {
    expect(uhrzeitText(19 * 60 + 5)).toBe('19:05');
    expect(uhrzeitMinuten('07:30')).toBe(450);
    expect(uhrzeitMinuten('25:99')).toBe(23 * 60 + 59);
    expect(uhrzeitMinuten('abends')).toBe(0);
  });
});

describe('liste', () => {
  it('trennt Zeilen, Kommas und Strichpunkte', () => {
    expect(liste('a@x.ch\n @y.ch ; b@z.ch,,')).toEqual(['a@x.ch', '@y.ch', 'b@z.ch']);
  });
});
