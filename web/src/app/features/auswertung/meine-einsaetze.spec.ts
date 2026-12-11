import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { meinLogAbfragen } from '../../core/api/generiert/fn/einsatz/mein-log-abfragen';
import { meineEinsaetzeAbfragen } from '../../core/api/generiert/fn/einsatz/meine-einsaetze-abfragen';
import { meinFeedbackSpeichern } from '../../core/api/generiert/fn/einsatz/mein-feedback-speichern';
import { meineFeedbacksAbfragen } from '../../core/api/generiert/fn/einsatz/meine-feedbacks-abfragen';
import { meineStatistikAbfragen } from '../../core/api/generiert/fn/einsatz/meine-statistik-abfragen';
import { Dateien } from '../dokumente/dateien';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { MeineEinsaetze } from './meine-einsaetze';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('MeineEinsaetze', () => {
  async function erzeugen(art: string, knoepfe: string[]) {
    const laden = vi.fn(async () => new Blob(['%PDF']));
    const invoke = vi.fn(async (fn: unknown) => {
      if (fn === meineStatistikAbfragen) {
        return {
          personen: [
            {
              kontoId: 'k1',
              name: 'Anna',
              einsaetze: 1,
              uebungen: 0,
              sekunden: 3600,
              reaktionMittel: 60,
              meter: 2000,
              einrueckoptionen: [],
            },
          ],
          monate: [],
        };
      }
      if (fn === meineEinsaetzeAbfragen) {
        return {
          einsicht: { art, knoepfe },
          einsaetze: [
            {
              id: 'e1',
              typname: 'Wasser',
              typfarbe: '#0055aa',
              meldung: 'Person im Fluss',
              alarmzeit: '2026-12-01T10:00:00Z',
              beendet: '2026-12-01T12:00:00Z',
              uebung: false,
              einrueckoption: 'Direkt',
              sekunden: 3600,
              replay: true,
              reviewFreigegeben: true,
              reviewGesichert: false,
            },
          ],
        };
      }
      if (fn === meineFeedbacksAbfragen) {
        return {
          einleitung: 'Bitte kurz antworten',
          anonym: true,
          felder: [
            { id: 'q1', art: 'area', bezeichnung: 'Was lief gut?', hinweis: null, optionen: null },
            { id: 'q2', art: 'check', bezeichnung: 'Zufrieden', hinweis: null, optionen: null },
          ],
          anfragen: [
            {
              einsatzId: 'e1',
              typname: 'Wasser',
              typfarbe: '#0055aa',
              meldung: 'Person im Fluss',
              alarmzeit: '2026-12-01T10:00:00Z',
              bis: '2026-12-08T10:00:00Z',
              mitteilung: null,
              beantwortet: null,
              werte: {},
            },
          ],
        };
      }
      if (fn === meinLogAbfragen) {
        return [{ id: 1, zeit: '2026-12-01T10:00:00Z', art: 'start', daten: {} }];
      }
      return null;
    });
    TestBed.configureTestingModule({
      imports: [
        MeineEinsaetze,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        provideRouter([]),
        { provide: Api, useValue: { invoke } },
        { provide: Dateien, useValue: { laden } },
        {
          provide: OrganisationKontext,
          useValue: { kennung: signal('demo'), darf: () => signal(false) },
        },
      ],
    });
    const fixture = TestBed.createComponent(MeineEinsaetze);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke, laden };
  }

  it('zeigt Liste, Knöpfe nach Einstellung und lädt das Log auf Klick', async () => {
    const { fixture, invoke } = await erzeugen('anonym', ['log']);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="meine-einsaetze"]')?.textContent).toContain(
      'Person im Fluss',
    );
    expect(el.querySelector('[data-test="mein-replay"]')).toBeNull();
    (el.querySelector('[data-test="mein-log"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    expect(invoke).toHaveBeenCalledWith(meinLogAbfragen, { mandant: 'demo', id: 'e1' });
    expect(el.querySelector('[data-test="mein-log-liste"]')).not.toBeNull();
  });

  it('zeigt bei ausgeschalteter Einsicht nur den Hinweis', async () => {
    const { fixture } = await erzeugen('aus', []);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="einsicht-aus"]')).not.toBeNull();
    expect(el.querySelector('[data-test="meine-einsaetze"]')).toBeNull();
    expect(el.querySelector('[data-test="meine-statistik"]')).not.toBeNull();
  });

  it('bietet das freigegebene Review nach Einstellung an und lädt das PDF', async () => {
    URL.createObjectURL = vi.fn(() => 'blob:x');
    URL.revokeObjectURL = vi.fn();
    const { fixture, laden } = await erzeugen('voll', ['aar', 'aar_pdf']);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="mein-review"]')).not.toBeNull();
    expect(el.querySelector('[data-test="mein-review-docx"]')).toBeNull();
    (el.querySelector('[data-test="mein-review-pdf"]') as HTMLButtonElement).click();
    await ruhe();
    expect(laden).toHaveBeenCalledWith(
      'demo',
      'meine/einsaetze/e1/review/dokument?format=pdf&sprache=de',
    );
    expect(el.querySelector('[data-test="mein-review-gesichert"]')).toBeNull();
  });

  it('beantwortet eine offene Feedback-Anfrage', async () => {
    const { fixture, invoke } = await erzeugen('anonym', []);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="mein-feedback"]')?.textContent).toContain(
      'Bitte kurz antworten',
    );
    const feld = el.querySelector('#me1-q1') as HTMLTextAreaElement;
    feld.value = 'Gute Absprache';
    feld.dispatchEvent(new Event('input'));
    (el.querySelector('#me1-q2') as HTMLInputElement).click();
    fixture.detectChanges();
    (el.querySelector('[data-test="fb-senden"]') as HTMLButtonElement).click();
    await ruhe();
    expect(invoke).toHaveBeenCalledWith(meinFeedbackSpeichern, {
      mandant: 'demo',
      id: 'e1',
      body: { werte: { q1: 'Gute Absprache', q2: '1' } },
    });
  });
});
