import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { feedbackAbfragen } from '../../core/api/generiert/fn/review/feedback-abfragen';
import { feedbackAnfordern } from '../../core/api/generiert/fn/review/feedback-anfordern';
import { feedbackSchliessen } from '../../core/api/generiert/fn/review/feedback-schliessen';
import { reviewlogAbfragen } from '../../core/api/generiert/fn/review/reviewlog-abfragen';
import { FeedbackDto } from '../../core/api/generiert/models/feedback-dto';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { auszaehlen } from './feedback-felder';
import { ReviewFeedback, logFiltern } from './review-feedback';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

const felder = [
  { id: 'q1', art: 'area', bezeichnung: 'Was lief gut?', hinweis: null, optionen: null },
  { id: 'q2', art: 'select', bezeichnung: 'Note', hinweis: null, optionen: ['gut', 'schlecht'] },
  { id: 'q3', art: 'check', bezeichnung: 'Zufrieden', hinweis: null, optionen: null },
];

function dto(teil: Partial<FeedbackDto> = {}): FeedbackDto {
  return {
    an: true,
    tage: 7,
    anonym: false,
    felder,
    anfrage: {
      erstellt: '2026-12-01T12:00:00Z',
      von: 'Rita',
      bis: '2026-12-08T12:00:00Z',
      mitteilung: null,
      geschlossen: null,
      erinnert: null,
      offen: true,
      gefragt: 2,
      beantwortet: 1,
      ausstehend: ['Beat'],
    },
    antworten: [
      {
        id: 'a1',
        name: 'Anna',
        nummer: 1,
        geaendert: '2026-12-02T10:00:00Z',
        werte: { q1: 'Alles', q2: 'gut', q3: '1' },
      },
    ],
    personen: 2,
    darfAnfordern: true,
    ...teil,
  };
}

describe('ReviewFeedback', () => {
  it('Hilfsfunktionen', () => {
    const z = auszaehlen(felder, [
      { werte: { q2: 'gut', q3: '1' } },
      { werte: { q2: 'gut' } },
      { werte: { q2: 'schlecht', q3: '1' } },
    ]);
    expect(z.map((x) => x.feld.id)).toEqual(['q2', 'q3']);
    expect(z[0].werte).toEqual([
      { wert: 'gut', anzahl: 2 },
      { wert: 'schlecht', anzahl: 1 },
    ]);
    expect(z[1].werte).toEqual([{ wert: '1', anzahl: 2 }]);

    const zeilen = [
      { id: 1, zeit: '', art: 'a', daten: {}, kontoId: null, person: 'Anna' },
      { id: 2, zeit: '', art: 'b', daten: {}, kontoId: null, person: 'Beat' },
    ];
    expect(logFiltern(zeilen, ' anna ', () => '').map((l) => l.id)).toEqual([1]);
    expect(
      logFiltern(zeilen, 'start', (l) => (l.id === 2 ? 'Start' : '')).map((l) => l.id),
    ).toEqual([2]);
    expect(logFiltern(zeilen, '', () => '').length).toBe(2);
  });

  async function erzeugen(d: FeedbackDto) {
    const invoke = vi.fn(async (fn: unknown) => {
      if (fn === feedbackAnfordern) {
        return { benachrichtigt: 1, feedback: d };
      }
      if (fn === reviewlogAbfragen) {
        return [{ id: 1, zeit: '2026-12-01T10:00:00Z', art: 'start', daten: {}, person: 'Anna' }];
      }
      return fn === feedbackAbfragen || fn === feedbackSchliessen ? d : null;
    });
    TestBed.configureTestingModule({
      imports: [
        ReviewFeedback,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        { provide: Api, useValue: { invoke } },
        {
          provide: OrganisationKontext,
          useValue: { kennung: signal('demo'), darf: () => signal(true) },
        },
      ],
    });
    const fixture = TestBed.createComponent(ReviewFeedback);
    fixture.componentRef.setInput('id', 'e1');
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt Stand und Antworten und erinnert mit Frist und Mitteilung', async () => {
    const { fixture, invoke } = await erzeugen(dto());
    const el: HTMLElement = fixture.nativeElement;
    expect(invoke).toHaveBeenCalledWith(feedbackAbfragen, {
      mandant: 'demo',
      id: 'e1',
      anonym: false,
    });
    expect(el.querySelector('[data-test="fb-ausstehend"]')?.textContent).toContain('Beat');
    expect(el.querySelectorAll('[data-test="fb-antwort"]').length).toBe(1);
    expect(el.querySelector('[data-test="fb-uebersicht"]')).not.toBeNull();

    const tage = el.querySelector('[data-test="fb-tage"]') as HTMLInputElement;
    tage.value = '3';
    tage.dispatchEvent(new Event('input'));
    const m = el.querySelector('[data-test="fb-mitteilung"]') as HTMLTextAreaElement;
    m.value = 'Bitte noch';
    m.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
    (el.querySelector('[data-test="fb-anfordern"]') as HTMLButtonElement).click();
    await ruhe();
    expect(invoke).toHaveBeenCalledWith(feedbackAnfordern, {
      mandant: 'demo',
      id: 'e1',
      body: { tage: 3, mitteilung: 'Bitte noch' },
    });

    (el.querySelector('[data-test="fb-schliessen"]') as HTMLButtonElement).click();
    await ruhe();
    expect(invoke).toHaveBeenCalledWith(feedbackSchliessen, { mandant: 'demo', id: 'e1' });
  });

  it('zeigt das Log mit Suche', async () => {
    const { fixture, invoke } = await erzeugen(dto({ an: false }));
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="fb-aus"]')).not.toBeNull();
    (el.querySelector('[data-test="reiter-log"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    expect(invoke).toHaveBeenCalledWith(reviewlogAbfragen, { mandant: 'demo', id: 'e1' });
    expect(el.querySelector('[data-test="review-log"]')?.textContent).toContain('Anna');
  });
});
