import { MonatDto } from '../../core/api/generiert/models/monat-dto';
import { PersonKennzahlenDto } from '../../core/api/generiert/models/person-kennzahlen-dto';

/** Zeitraum der Statistik (LO-05, LO-06): gesamt, ein Kalenderjahr oder von–bis (Datum, beide eingeschlossen). */
export type Zeitraum =
  { art: 'gesamt' } | { art: 'jahr'; jahr: number } | { art: 'bereich'; von: string; bis: string };

export type Art = 'alle' | 'einsatz' | 'uebung';

/** Grenzen der Alarmzeit als ISO-Zeitpunkte in Ortszeit; leere Datumsfelder lassen die Grenze offen. */
export function grenzen(z: Zeitraum): { von?: string; bis?: string } {
  if (z.art === 'jahr') {
    return {
      von: new Date(z.jahr, 0, 1).toISOString(),
      bis: new Date(new Date(z.jahr + 1, 0, 1).getTime() - 1).toISOString(),
    };
  }

  if (z.art === 'bereich') {
    const tag = (d: string) => (/^\d{4}-\d{2}-\d{2}$/.test(d) ? d.split('-').map(Number) : null);
    const v = tag(z.von);
    const b = tag(z.bis);
    return {
      von: v ? new Date(v[0], v[1] - 1, v[2]).toISOString() : undefined,
      bis: b ? new Date(new Date(b[0], b[1] - 1, b[2] + 1).getTime() - 1).toISOString() : undefined,
    };
  }

  return {};
}

/** Sekunden als Stunden:Minuten, z. B. 3:05. */
export function dauer(sekunden: number | string | null | undefined): string {
  const s = Number(sekunden);
  if (sekunden == null || !Number.isFinite(s)) {
    return '–';
  }

  const minuten = Math.round(s / 60);
  return `${Math.floor(minuten / 60)}:${String(minuten % 60).padStart(2, '0')}`;
}

/** Sekunden als Minuten mit einer Stelle, z. B. für die Reaktionszeit. */
export function minuten(sekunden: number | string | null | undefined): string {
  const s = Number(sekunden);
  return sekunden == null || !Number.isFinite(s) ? '–' : (s / 60).toFixed(1);
}

/** Meter als Kilometer mit einer Stelle. */
export function km(meter: number | string): string {
  return (Number(meter) / 1000).toFixed(1);
}

/** Höchster Monatswert für die Balken (mindestens 1). */
export function monatMax(monate: readonly MonatDto[]): number {
  return Math.max(1, ...monate.map((m) => Number(m.einsaetze) + Number(m.uebungen)));
}

const zelle = (wert: string | number): string => {
  const text = String(wert);
  // Formeln in Tabellenprogrammen verhindern und Trennzeichen maskieren
  const sicher = /^[=+\-@\t\r]/.test(text) ? `'${text}` : text;
  return /[;"\n\r]/.test(sicher) ? `"${sicher.replaceAll('"', '""')}"` : sicher;
};

/** Statistik pro Person als CSV (LO-05): Strichpunkt, BOM für Excel, Zeiten in Stunden:Minuten. */
export function personenCsv(
  personen: readonly PersonKennzahlenDto[],
  kopf: readonly string[],
): string {
  const zeilen = personen.map((p) =>
    [
      p.name,
      Number(p.einsaetze),
      Number(p.uebungen),
      dauer(p.sekunden),
      minuten(p.reaktionMittel),
      minuten(p.eintreffMittel ?? null),
      dauer(p.vorOrtSekunden ?? 0),
      dauer(p.wassersekunden ?? 0),
      Number(p.suchgebiet ?? 0),
      Number(p.fahrten ?? 0),
      km(Number(p.fahrtMeter ?? 0)),
      km(p.meter),
      p.einrueckoptionen.map((o) => `${o.name} (${Number(o.anzahl)})`).join(', '),
    ]
      .map(zelle)
      .join(';'),
  );
  return '﻿' + [kopf.map(zelle).join(';'), ...zeilen].join('\r\n') + '\r\n';
}
