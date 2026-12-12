import { describe, expect, it } from 'vitest';
import { distanz } from '../lage/geo';
import { BEISPIEL, PERSONEN } from './demo-daten';
import { DemoServer, neuerStand, schritt, vorgabenUebernehmen } from './demo-server';

const ICH = { id: 'demo-ich', name: 'Ich' };
const basis = '/api/t/_demo/';

function server(beispiel = true) {
  let jetzt = Date.parse('2026-12-11T10:00:00Z');
  const geaendert: (string | null)[] = [];
  const s = new DemoServer(
    neuerStand(beispiel, ICH, jetzt),
    (id) => geaendert.push(id),
    () => jetzt,
  );
  return { s, geaendert, weiter: (ms: number) => (jetzt += ms) };
}

describe('DemoServer', () => {
  it('liefert den Beispieleinsatz an der Reuss (DM-04)', () => {
    const { s } = server();
    const liste = s.bearbeiten('GET', basis + 'einsaetze', null)?.body as { id: string }[];
    expect(liste).toHaveLength(1);
    const lage = s.bearbeiten('GET', basis + 'einsaetze/' + liste[0].id, null)?.body as {
      einsatz: { meldung: string };
      rettlinge: unknown[];
      externe: unknown[];
      ich: { teilnehmend: boolean };
    };
    expect(lage.einsatz.meldung).toBe(BEISPIEL.meldung);
    expect(lage.rettlinge).toHaveLength(1);
    expect(lage.externe).toHaveLength(1);
    expect(lage.ich.teilnehmend).toBe(false);
    const bild = s.bearbeiten('GET', basis + `einsaetze/${liste[0].id}/lagebild`, null)?.body as {
      pls: unknown;
      markierungen: unknown[];
    };
    expect(bild.pls).not.toBeNull();
    expect(bild.markierungen.length).toBeGreaterThan(0);
  });

  it('startet leer ohne Einsatz und lässt selbst einen starten', () => {
    const { s, geaendert } = server(false);
    expect(s.bearbeiten('GET', basis + 'einsaetze', null)?.body).toEqual([]);
    const kurz = s.bearbeiten('POST', basis + 'einsaetze', {
      einsatztypId: 'demo-typ-wasser',
      meldung: 'Test',
    })?.body as { id: string; teilnehmend: boolean };
    expect(kurz.teilnehmend).toBe(true);
    expect(geaendert).toContain(kurz.id);
  });

  it('setzt den eigenen Status und meldet die Eintreffzeit (ST-04, ST-06)', () => {
    const { s } = server(false);
    const { id } = s.bearbeiten('POST', basis + 'einsaetze', { meldung: 'Test' })?.body as {
      id: string;
    };
    expect(s.bearbeiten('PUT', basis + `einsaetze/${id}/status`, { code: 'xyz' })?.status).toBe(
      400,
    );
    s.bearbeiten('PUT', basis + `einsaetze/${id}/status`, { code: 'travel', etaMinuten: 12 });
    const lage = s.bearbeiten('GET', basis + `einsaetze/${id}`, null)?.body as {
      ich: { kontoId: string };
      status: { code: string }[];
      einsatzkraefte: { kontoId: string; status: string; eta: string; etaQuelle: string }[];
    };
    const ich = lage.einsatzkraefte.find((k) => k.kontoId === lage.ich.kontoId)!;
    expect(ich.status).toBe('travel');
    expect(ich.etaQuelle).toBe('manuell');
    expect(Date.parse(ich.eta)).toBe(Date.parse('2026-12-11T10:12:00Z'));
    expect(lage.status.length).toBeGreaterThan(5);
  });

  it('verweigert Leitungsfunktionen als gewöhnliche Einsatzkraft (DM-06)', () => {
    const { s } = server(false);
    const { id } = s.bearbeiten('POST', basis + 'einsaetze', { meldung: 'Test' })?.body as {
      id: string;
    };
    s.stand.leitung = false;
    const a = s.bearbeiten('PUT', basis + `einsaetze/${id}/pls`, { breite: 47, laenge: 8 });
    expect(a?.status).toBe(403);
    expect(s.bearbeiten('POST', basis + 'einsaetze', { meldung: 'x' })?.status).toBe(403);
  });

  it('lässt im selbst gestarteten Einsatz Kräfte annehmen und zum PLS fahren (DM-05)', () => {
    const { s, weiter } = server(false);
    const { id } = s.bearbeiten('POST', basis + 'einsaetze', { meldung: 'Test' })?.body as {
      id: string;
    };
    s.bearbeiten('PUT', basis + `einsaetze/${id}/pls`, { breite: 47.05, laenge: 8.3 });
    for (let i = 0; i < 10; i++) {
      weiter(3000);
      s.takt();
    }
    const e = s.stand.einsaetze[0];
    expect(e.kraefte.length).toBe(4);
    const vorher = e.kraefte.map((k) =>
      distanz({ lat: +k.breite!, lon: +k.laenge! }, { lat: 47.05, lon: 8.3 }),
    );
    for (let i = 0; i < 100; i++) {
      s.takt();
    }
    const nachher = e.kraefte.map((k) =>
      distanz({ lat: +k.breite!, lon: +k.laenge! }, { lat: 47.05, lon: 8.3 }),
    );
    expect(nachher[1]).toBeLessThan(vorher[1]);
  });

  it('simuliert Fund und Rettung im Beispiel und antwortet auf eigene Nachrichten', () => {
    const { s } = server();
    const e = s.stand.einsaetze[0];
    s.bearbeiten('POST', basis + `einsaetze/${e.einsatz.id}/annehmen`, {
      einrueckoptionId: 'demo-opt-ort',
    });
    s.bearbeiten('POST', basis + `einsaetze/${e.einsatz.id}/nachrichten`, { text: 'Hallo' });
    for (let i = 0; i < 80; i++) {
      s.takt();
    }
    expect(e.rettlinge[0].stand).toBe('Gerettet');
    expect(e.kraefte.map((k) => k.kontoId)).toContain(PERSONEN[4].id);
    expect(e.nachrichten.some((n) => n.text === 'Verstanden.')).toBe(true);
  });

  it('simuliert Notrufe: Carla löst aus, Beat quittiert; ein eigener wird quittiert (SO-07)', () => {
    const { s } = server();
    const e = s.stand.einsaetze[0];
    const pfad = basis + `einsaetze/${e.einsatz.id}/`;
    interface Stand {
      notrufAn: boolean;
      notrufe: { id: string; eigener: boolean; quittiert: string | null; name: string }[];
    }
    const stand = () => s.bearbeiten('GET', pfad + 'sicherheit', null)?.body as Stand;
    expect(stand().notrufAn).toBe(true);
    expect(s.bearbeiten('POST', pfad + 'notrufe', {})?.status).toBe(403);
    s.bearbeiten('POST', pfad + 'annehmen', { einrueckoptionId: 'demo-opt-ort' });
    for (let i = 0; i < 25; i++) {
      s.takt();
    }
    const carla = stand().notrufe.find((n) => !n.eigener);
    expect(carla?.name).toBe(PERSONEN[1].name);
    expect(carla?.quittiert).toBeNull();
    for (let i = 0; i < 3; i++) {
      s.takt();
    }
    expect(stand().notrufe.find((n) => !n.eigener)?.quittiert).not.toBeNull();

    expect(s.bearbeiten('POST', pfad + 'notrufe', {})?.status).toBe(200);
    const eigener = stand().notrufe.find((n) => n.eigener)!;
    expect(eigener.quittiert).toBeNull();
    s.takt();
    s.takt();
    expect(stand().notrufe.find((n) => n.eigener)?.quittiert).not.toBeNull();
    expect(s.bearbeiten('POST', pfad + `notrufe/${eigener.id}/beenden`, {})?.status).toBe(200);
    for (let i = 0; i < 5; i++) {
      s.takt();
    }
    expect(stand().notrufe).toEqual([]);
    expect(e.log.some((z) => z.art === 'sos_ende')).toBe(true);
  });

  it('übernimmt ohne Daten die Vorgaben der Organisation (DM-08)', () => {
    const stand = vorgabenUebernehmen(neuerStand(false, ICH), {
      standorte: { kategorien: [], eigenschaften: [], standorte: [] },
      typen: [
        {
          id: 'typ-1',
          name: 'Fluss',
          farbe: '#ff0000',
          kategorie: 'Primaer',
          funktionen: [],
          darfStarten: false,
          aufzeichnung: false,
        },
      ],
    });
    const s = new DemoServer(stand);
    const typen = s.bearbeiten('GET', basis + 'einsatztypen', null)?.body as {
      id: string;
      darfStarten: boolean;
    }[];
    expect(typen.map((t) => t.id)).toEqual(['typ-1']);
    expect(typen[0].darfStarten).toBe(true);
    const kurz = s.bearbeiten('POST', basis + 'einsaetze', { einsatztypId: 'typ-1', meldung: 'X' })
      ?.body as { typname: string };
    expect(kurz.typname).toBe('Fluss');
    expect(
      vorgabenUebernehmen(neuerStand(true, ICH), { standorte: null, typen: [] }).typen,
    ).toBeUndefined();
  });

  it('steht ohne Simulation still', () => {
    const { s } = server();
    s.stand.simulation = false;
    const vorher = JSON.stringify(s.stand);
    s.takt();
    expect(JSON.stringify(s.stand)).toBe(vorher);
  });

  it('gibt für das Gewässernetz die Overpass-Abfrage zurück (DM-03)', () => {
    const { s } = server();
    const netz = s.bearbeiten(
      'GET',
      '/api/geodaten/gewaessernetz?radius=3000&breite=47.05&laenge=8.3',
      null,
    )?.body as { stand: string; abfrage: string };
    expect(netz.stand).toBe('Ausstehend');
    expect(netz.abfrage).toContain('around:3000,47.05,8.3');
  });

  it('kennt Unbekanntes nicht', () => {
    const { s } = server();
    expect(s.bearbeiten('GET', basis + 'funk/kanaele', null)).toBeNull();
  });

  it('bewegt höchstens die gegebene Strecke', () => {
    const a = { lat: 47, lon: 8 };
    const b = { lat: 47.01, lon: 8 };
    expect(distanz(a, schritt(a, b, 100))).toBeCloseTo(100, 0);
    expect(schritt(a, b, 5000)).toEqual(b);
  });
});
