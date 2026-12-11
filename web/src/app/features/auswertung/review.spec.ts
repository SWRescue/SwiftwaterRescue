import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { meinReviewAbfragen } from '../../core/api/generiert/fn/einsatz/mein-review-abfragen';
import { reviewAbfragen } from '../../core/api/generiert/fn/review/review-abfragen';
import { reviewSpeichern } from '../../core/api/generiert/fn/review/review-speichern';
import { reviewStatusSetzen } from '../../core/api/generiert/fn/review/review-status-setzen';
import { ReviewDto } from '../../core/api/generiert/models/review-dto';
import { Dateien } from '../dokumente/dateien';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Review, dateiname, markeEinfuegen, zustand } from './review';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

function dto(teil: Partial<ReviewDto> = {}): ReviewDto {
  return {
    einsatzId: 'e1',
    typname: 'Wasser Rettung',
    meldung: 'Person im Fluss',
    alarmzeit: '2026-12-01T10:00:00Z',
    beendet: '2026-12-01T12:00:00Z',
    uebung: false,
    einrichtung: {
      titel: 'After Action Review',
      organisation: 'SRT',
      logo: null,
      felder: [
        { id: 'f1', art: 'head', bezeichnung: 'Ablauf', hinweis: null, optionen: null },
        { id: 'f2', art: 'area', bezeichnung: 'Was lief gut?', hinweis: null, optionen: null },
        { id: 'f3', art: 'select', bezeichnung: 'Wetter', hinweis: null, optionen: ['Regen'] },
        { id: 'f4', art: 'check', bezeichnung: 'Nachbesprechung', hinweis: null, optionen: null },
      ],
      abschnitte: ['people', 'res', 'wt'],
      downloads: ['pdf:rel'],
    },
    vorhanden: true,
    status: 0,
    werte: { f2: 'Gut', f4: '1' },
    geaendert: '2026-12-02T10:00:00Z',
    geaendertVon: 'Rita',
    freigegeben: null,
    freigegebenVon: null,
    bilder: [],
    einsatzkraefte: [
      {
        name: 'Anna',
        einrueckoption: 'Direkt',
        angenommen: '2026-12-01T10:05:00Z',
        sekunden: 3600,
      },
    ],
    rettlinge: [],
    externe: [],
    feedback: [],
    tabellen: [
      {
        abschnitt: 'wt',
        titel: 'review.abschnitt_wt',
        spalten: ['review.wt_person', 'review.wt_dauer', 'review.wt_schutz'],
        zeilen: [
          [
            { text: 'Anna', schluessel: false, freitext: false },
            { sekunden: 900, schluessel: false, freitext: false },
            { text: 'sicherheit.schutz.wet', schluessel: true, freitext: false },
          ],
        ],
      },
    ],
    darfBearbeiten: true,
    darfFreigeben: true,
    ...teil,
  };
}

describe('Review', () => {
  it('Hilfsfunktionen', () => {
    expect(zustand({ status: 1, vorhanden: true })).toBe('rel');
    expect(zustand({ status: '2', vorhanden: true })).toBe('nr');
    expect(zustand({ status: 0, vorhanden: false })).toBe('wip');
    expect(dateiname({ alarmzeit: '2026-12-01T10:00:00Z', typname: 'Wasser Rettung' }, 'pdf')).toBe(
      'AAR_2026-12-01_Wasser_Rettung.pdf',
    );
    expect(markeEinfuegen('ab', '[Bild x]', 1)).toBe('a\n[Bild x]\nb');
    expect(markeEinfuegen('', '[Bild x]', null)).toBe('[Bild x]');
    expect(markeEinfuegen('a\n', '[Bild x]', null)).toBe('a\n[Bild x]');
  });

  async function erzeugen(r: ReviewDto, meine = false) {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === reviewAbfragen ||
      fn === meinReviewAbfragen ||
      fn === reviewSpeichern ||
      fn === reviewStatusSetzen
        ? r
        : null,
    );
    const laden = vi.fn(async () => new Blob(['x']));
    TestBed.configureTestingModule({
      imports: [
        Review,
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
    const fixture = TestBed.createComponent(Review);
    fixture.componentRef.setInput('id', 'e1');
    fixture.componentRef.setInput('meine', meine);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return { fixture, invoke, laden };
  }

  it('zeigt das Formular nach der Einrichtung und speichert mit Freigabe', async () => {
    const { fixture, invoke } = await erzeugen(dto());
    const el: HTMLElement = fixture.nativeElement;
    expect(invoke).toHaveBeenCalledWith(reviewAbfragen, { mandant: 'demo', id: 'e1' });
    expect(el.querySelector('#r-f2')).not.toBeNull();
    expect((el.querySelector('#r-f4') as HTMLInputElement).checked).toBe(true);
    expect(el.querySelector('[data-test="review-personen"]')?.textContent).toContain('Anna');
    expect(el.querySelector('[data-test="review-ext"]')).toBeNull();
    const wt = el.querySelector('[data-test="review-wt"]')?.textContent ?? '';
    expect(wt).toContain('Anna');
    expect(wt).toContain('0:15');
    // PDF erst nach der Freigabe erlaubt
    expect((el.querySelector('[data-test="dokument-pdf"]') as HTMLButtonElement).disabled).toBe(
      true,
    );

    (el.querySelector('[data-test="freigeben"]') as HTMLButtonElement).click();
    await ruhe();
    expect(invoke).toHaveBeenCalledWith(reviewSpeichern, {
      mandant: 'demo',
      id: 'e1',
      body: { werte: { f2: 'Gut', f4: '1' }, freigeben: true },
    });
  });

  it('setzt den Zustand «nicht relevant»', async () => {
    const { fixture, invoke } = await erzeugen(dto());
    (
      fixture.nativeElement.querySelector('[data-test="nicht-relevant"]') as HTMLButtonElement
    ).click();
    await ruhe();
    expect(invoke).toHaveBeenCalledWith(reviewStatusSetzen, {
      mandant: 'demo',
      id: 'e1',
      body: { status: 2 },
    });
  });

  it('unter «Meine Einsätze» nur lesend mit Download', async () => {
    const { fixture, invoke, laden } = await erzeugen(
      dto({ status: 1, darfBearbeiten: false, darfFreigeben: false }),
      true,
    );
    const el: HTMLElement = fixture.nativeElement;
    expect(invoke).toHaveBeenCalledWith(meinReviewAbfragen, { mandant: 'demo', id: 'e1' });
    expect(el.querySelector('#r-f2')).toBeNull();
    expect(el.querySelector('[data-test="feld-f2"]')?.textContent).toContain('Gut');
    expect(el.querySelector('[data-test="speichern"]')).toBeNull();
    expect(el.querySelector('[data-test="anonym"]')).toBeNull();
    URL.createObjectURL = vi.fn(() => 'blob:x');
    URL.revokeObjectURL = vi.fn();
    (el.querySelector('[data-test="dokument-pdf"]') as HTMLButtonElement).click();
    await ruhe();
    expect(laden).toHaveBeenCalledWith(
      'demo',
      'meine/einsaetze/e1/review/dokument?format=pdf&sprache=de',
    );
  });
});
