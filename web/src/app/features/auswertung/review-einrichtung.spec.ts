import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { revieweinrichtungAbfragen } from '../../core/api/generiert/fn/review/revieweinrichtung-abfragen';
import { revieweinrichtungSpeichern } from '../../core/api/generiert/fn/review/revieweinrichtung-speichern';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { ReviewEinrichtung, optionenLesen, verschieben } from './review-einrichtung';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('ReviewEinrichtung', () => {
  it('Hilfsfunktionen', () => {
    expect(verschieben(['a', 'b', 'c'], 0, 1)).toEqual(['b', 'a', 'c']);
    expect(verschieben(['a', 'b'], 0, -1)).toEqual(['a', 'b']);
    expect(optionenLesen(' Regen \n\nSonne\nRegen')).toEqual(['Regen', 'Sonne']);
  });

  it('lädt, ergänzt ein Feld und speichert Abschnitte und Dokumente', async () => {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === revieweinrichtungAbfragen
        ? {
            titel: 'After Action Review',
            organisation: '',
            logo: null,
            felder: [
              { id: 'f1', art: 'date', bezeichnung: 'Datum', hinweis: null, optionen: null },
            ],
            abschnitte: ['inc'],
            downloads: ['pdf:rel'],
            feedback: {
              an: true,
              einleitung: 'Danke',
              tage: 7,
              anonym: false,
              typen: [],
              felder: [],
            },
          }
        : null,
    );
    TestBed.configureTestingModule({
      imports: [
        ReviewEinrichtung,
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
    const fixture = TestBed.createComponent(ReviewEinrichtung);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    // Formularfelder melden sich erst nach einem Mikrotask an
    await fixture.whenStable();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelectorAll('[data-test="feld"]').length).toBe(1);

    (el.querySelector('[data-test="feld-neu"]') as HTMLButtonElement).click();
    (el.querySelector('[data-test="abschnitt-log"]') as HTMLInputElement).click();
    (el.querySelector('[data-test="download-docx-wip"]') as HTMLInputElement).click();
    (el.querySelector('[data-test="fb-feld-neu"]') as HTMLButtonElement).click();
    (el.querySelector('[data-test="fb-anonym"]') as HTMLInputElement).click();
    fixture.detectChanges();
    expect(el.querySelectorAll('[data-test="feld"]').length).toBe(2);

    (el.querySelector('[data-test="speichern"]') as HTMLButtonElement).click();
    await ruhe();
    const aufruf = (invoke.mock.calls as unknown[][]).find(
      (c) => c[0] === revieweinrichtungSpeichern,
    );
    const body = (aufruf?.[1] as unknown as { body: Record<string, unknown> }).body;
    expect(body['abschnitte']).toEqual(['inc', 'log']);
    expect(body['downloads']).toEqual(['pdf:rel', 'docx:wip']);
    expect((body['felder'] as unknown[]).length).toBe(2);
    const fb = body['feedback'] as { felder: unknown[]; anonym: boolean };
    expect(fb.felder.length).toBe(1);
    expect(fb.anonym).toBe(true);
  });
});
