import { KennlinieDto } from '../../core/api/generiert/models/kennlinie-dto';
import { VorhersagepunktDto } from '../../core/api/generiert/models/vorhersagepunkt-dto';
import { kennlinienbild, pegelBei, profilbild, teilung, verlaufsbild } from './fliess';

function punkt(stunde: number, mitte: number, gemessen: boolean): VorhersagepunktDto {
  return {
    zeit: new Date(Date.UTC(2026, 11, 12, stunde)).toISOString(),
    abfluss: 10,
    gemessen,
    drift: { tief: mitte * 0.8, mitte, hoch: mitte * 1.2 },
  };
}

function kennlinie(teil: Partial<KennlinieDto> = {}): KennlinieDto {
  return {
    stationId: '2018',
    name: 'Mellingen',
    gewaesser: 'Reuss',
    quelle: 'profil',
    a: 0.5,
    m: 0.4,
    r2: 0.98,
    manuell: false,
    meldung: null,
    aktualisiert: '2026-12-12T10:00:00Z',
    abfluss: 100,
    abflussTief: 20,
    abflussHoch: 400,
    anzahl: 1000,
    geschwindigkeit: 3.15,
    drift: { tief: 2.5, mitte: 2.8, hoch: 3.4 },
    gefaelle: null,
    sohlenbreite: null,
    anpassung: [
      [20, 1.66],
      [100, 3.15],
      [400, 5.5],
    ],
    schwellen: [300, 500],
    kennwerte: [
      { abfluss: 20, pegel: 340.5, flaeche: 12, geschwindigkeit: 1.66 },
      { abfluss: 400, pegel: 343.5, flaeche: 70, geschwindigkeit: 5.5 },
    ],
    profile: [
      {
        gewiss: 1,
        abstand: 50,
        datum: '2019',
        abschnitt: 'A',
        punkte: [
          [0, 345],
          [10, 340],
          [30, 339],
          [40, 345],
        ],
      },
    ],
    ...teil,
  };
}

describe('Fliessgeschwindigkeit (PA-09, PA-10)', () => {
  it('teilt Achsen rund', () => {
    expect(teilung(9)).toEqual([0, 2.5, 5, 7.5, 10]);
    expect(teilung(0)).toEqual([0]);
  });

  it('zeichnet die Driftspanne mit Messung, Vorhersage, jetzt und eingestellter Geschwindigkeit', () => {
    const reihe = [
      punkt(0, 1, true),
      punkt(1, 1.2, true),
      punkt(2, 1.5, false),
      punkt(3, 2, false),
    ];
    const b = verlaufsbild(reihe, 1.4, Date.UTC(2026, 11, 12, 1), 3.6)!;
    expect(b.band.startsWith('M')).toBe(true);
    expect(b.band.endsWith('Z')).toBe(true);
    expect(b.gemessen.split('L').length).toBe(2);
    expect(b.vorhersage.split('L').length).toBe(3);
    expect(b.jetzt).not.toBeNull();
    expect(b.eingestellt).not.toBeNull();
    expect(verlaufsbild([punkt(0, 1, true)], null, 0)).toBeNull();
  });

  it('liest den Pegel zwischen den Kennwerten', () => {
    const k = kennlinie();
    expect(pegelBei(k.kennwerte, 210)).toBeCloseTo(342, 3);
    expect(pegelBei(k.kennwerte, 500)).toBeNull();
  });

  it('zeichnet Kennlinie und Querprofil', () => {
    const b = kennlinienbild(kennlinie())!;
    expect(b.punkte.length).toBe(3);
    expect(b.schwellen.map((s) => s.stufe)).toEqual([2, 3]);
    expect(b.aktuell).not.toBeNull();
    expect(kennlinienbild(kennlinie({ a: null }))).toBeNull();

    const p = profilbild(kennlinie())!;
    // jetzt und Stufe 2 (300 m³/s); Stufe 3 liegt ausserhalb der Kennwerte
    expect(p.wasser.map((w) => w.stufe)).toEqual([null, 2]);
    expect(p.wasser[0].pfad).toContain('Z');
    expect(p.breite).toBe(40);
    expect(profilbild(kennlinie({ profile: [] }))).toBeNull();
  });
});
