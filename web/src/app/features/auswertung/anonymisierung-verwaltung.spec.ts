import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { anonymisierbareEinsaetzeAbfragen } from '../../core/api/generiert/fn/einsatz/anonymisierbare-einsaetze-abfragen';
import { anonymisieren } from '../../core/api/generiert/fn/einsatz/anonymisieren';
import { anonymisierungAbfragen } from '../../core/api/generiert/fn/einsatz/anonymisierung-abfragen';
import { anonymisierungSpeichern } from '../../core/api/generiert/fn/einsatz/anonymisierung-speichern';
import { AnonymisierungsstufeDto } from '../../core/api/generiert/models/anonymisierungsstufe-dto';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import {
  AnonymisierungVerwaltung,
  frist,
  fristSetzen,
  tageLesen,
} from './anonymisierung-verwaltung';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));
const stufe = (name: string, endgueltig: boolean): AnonymisierungsstufeDto => ({
  stufe: name,
  endgueltig,
  angeboten: true,
  vorgabeEinsatz: 30,
  vorgabeUebung: 7,
  fristen: [],
});

describe('Anonymisierung', () => {
  it('nimmt die Vorgabe, solange der Typ keine eigene Frist hat', () => {
    const s = stufe('anzeige', false);
    expect(frist(s, 't1', 'einsatz')).toBe(30);
    const neu = fristSetzen(s, 't1', 'uebung', null);
    expect(neu.fristen).toEqual([{ typId: 't1', einsatz: 30, uebung: null }]);
    expect(frist(neu, 't1', 'uebung')).toBeNull();
    expect(frist(fristSetzen(neu, 't1', 'einsatz', 5), 't1', 'uebung')).toBeNull();
  });

  it('liest leere oder negative Fristen als «nie»', () => {
    expect(tageLesen('')).toBeNull();
    expect(tageLesen(-1)).toBeNull();
    expect(tageLesen('12')).toBe(12);
  });

  async function erzeugen() {
    const invoke = vi.fn(async (fn: unknown) => {
      if (fn === anonymisierungAbfragen) {
        return {
          stufen: [stufe('anzeige', false), stufe('protokoll', true)],
          typen: [{ id: 't1', name: 'Fluss', farbe: '#0000ff', aktiv: true, sicherung: true }],
        };
      }
      if (fn === anonymisierbareEinsaetzeAbfragen) {
        return [
          {
            id: 'e1',
            typname: 'Fluss',
            typfarbe: '#0000ff',
            meldung: 'Person in der Aare',
            alarmzeit: '2026-05-01T10:00:00Z',
            beendet: '2026-05-01T12:00:00Z',
            uebung: false,
            erledigt: [],
            offen: ['anzeige', 'protokoll'],
          },
        ];
      }
      if (fn === anonymisieren) {
        return { angewendet: 1, fehler: [] };
      }
      return null;
    });
    TestBed.configureTestingModule({
      imports: [
        AnonymisierungVerwaltung,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        provideRouter([]),
        { provide: Api, useValue: { invoke } },
        {
          provide: OrganisationKontext,
          useValue: { kennung: signal('demo'), darf: () => signal(true) },
        },
      ],
    });
    const fixture = TestBed.createComponent(AnonymisierungVerwaltung);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    const klick = async (sel: string) => {
      (el.querySelector(sel) as HTMLInputElement).click();
      fixture.detectChanges();
      await ruhe();
      fixture.detectChanges();
    };
    return { fixture, invoke, el, klick };
  }

  it('wendet endgültige Stufen erst nach der Bestätigung an', async () => {
    const { invoke, el, klick } = await erzeugen();
    expect(el.querySelector('[data-test="einsaetze"]')?.textContent).toContain(
      'Person in der Aare',
    );
    await klick('[data-test="einsatz-wahl"]');
    await klick('[data-test="wahl-protokoll"]');
    const anwenden = () => el.querySelector('[data-test="anwenden"]') as HTMLButtonElement;
    expect(anwenden().disabled).toBe(true);
    await klick('[data-test="bestaetigt"]');
    expect(anwenden().disabled).toBe(false);
    await klick('[data-test="anwenden"]');
    expect(invoke).toHaveBeenCalledWith(anonymisieren, {
      mandant: 'demo',
      body: { einsaetze: ['e1'], stufen: ['anzeige', 'protokoll'] },
    });
  });

  it('speichert Fristen und Sicherung', async () => {
    const { invoke, klick } = await erzeugen();
    await klick('[data-test="reiter-einstellung"]');
    await klick('[data-test="sicherung"]');
    await klick('[data-test="angeboten-protokoll"]');
    await klick('button[type="submit"]');
    expect(invoke).toHaveBeenCalledWith(anonymisierungSpeichern, {
      mandant: 'demo',
      body: {
        stufen: [
          { stufe: 'anzeige', angeboten: true, fristen: [] },
          { stufe: 'protokoll', angeboten: false, fristen: [] },
        ],
        ohneSicherung: ['t1'],
      },
    });
  });
});
