import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { kreisLinie } from './lagekarte';
import { LagebildFenster } from './lagebild-fenster';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('LagebildFenster', () => {
  it('schickt Ansicht, Suchgebiet und Anonym und lädt das PDF herunter', async () => {
    TestBed.configureTestingModule({
      imports: [
        LagebildFenster,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: OrganisationKontext, useValue: { kennung: signal('demo') } },
      ],
    });
    const fixture = TestBed.createComponent(LagebildFenster);
    fixture.componentRef.setInput('einsatzId', 'e1');
    fixture.componentRef.setInput('suchgebiet', [
      [
        [46.9, 7.4],
        [46.8, 7.3],
      ],
    ]);
    fixture.componentRef.setInput('ansicht', () => [46, 7, 47, 8]);
    fixture.detectChanges();
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    (el.querySelector('[data-test="lagebild-ansicht"]') as HTMLInputElement).click();
    (el.querySelector('[data-test="lagebild-anonym"]') as HTMLInputElement).click();
    fixture.detectChanges();

    URL.createObjectURL = vi.fn(() => 'blob:x');
    URL.revokeObjectURL = vi.fn();
    (el.querySelector('[data-test="lagebild-erstellen"]') as HTMLButtonElement).click();
    const anfrage = TestBed.inject(HttpTestingController).expectOne((r) =>
      r.url.endsWith('/api/t/demo/einsaetze/e1/lagebild/pdf'),
    );
    expect(anfrage.request.method).toBe('POST');
    expect(anfrage.request.body).toEqual({
      anonym: true,
      sprache: 'de',
      ausschnitt: [46, 7, 47, 8],
      suchgebiet: [
        [
          [46.9, 7.4],
          [46.8, 7.3],
        ],
      ],
    });
    anfrage.flush(new Blob(['%PDF']));
    await ruhe();
    expect(URL.createObjectURL).toHaveBeenCalled();
  });

  it('Kreis als geschlossener Linienzug', () => {
    const l = kreisLinie({ lat: 47, lon: 8, r: 1000 });
    expect(l).toHaveLength(37);
    expect(l[0][0]).toBeCloseTo(47 + 1000 / 111320, 6);
    expect(l[36][0]).toBeCloseTo(l[0][0], 6);
  });
});
