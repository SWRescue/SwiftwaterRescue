import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { maengelAbfragen } from '../../core/api/generiert/fn/mittel-verwaltung/maengel-abfragen';
import { mangelErfassen } from '../../core/api/generiert/fn/mittel-verwaltung/mangel-erfassen';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Maengel } from './maengel';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('Maengel', () => {
  async function erzeugen() {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === maengelAbfragen
        ? {
            fahrzeuge: [
              {
                id: 'f1',
                name: 'Rettungsboot 1',
                kuerzel: 'RB1',
                farbe: '#1565c0',
                nichtEinsatzbereit: null,
              },
            ],
            maengel: [
              {
                id: 'm1',
                fahrzeugId: 'f1',
                text: 'Paddel fehlt',
                einsatzrelevant: true,
                erfasst: '2026-12-01T10:00:00Z',
                erfasstVon: 'Test Person',
                behoben: null,
                behobenVon: null,
                bemerkung: null,
              },
            ],
          }
        : {},
    );
    TestBed.configureTestingModule({
      imports: [
        Maengel,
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
    const fixture = TestBed.createComponent(Maengel);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt die Mängel je Fahrzeug', async () => {
    const { fixture } = await erzeugen();
    expect(fixture.nativeElement.textContent).toContain('Rettungsboot 1');
    expect(fixture.nativeElement.textContent).toContain('Paddel fehlt');
  });

  it('erfasst einen Mangel', async () => {
    const { fixture, invoke } = await erzeugen();
    fixture.nativeElement.querySelector('[data-test="mangel-neu"]').click();
    fixture.detectChanges();
    await fixture.whenStable();
    const form = fixture.nativeElement.querySelector('[data-test="mangel-form"]');
    const text = form.querySelector('textarea[name="text"]') as HTMLTextAreaElement;
    text.value = 'Bremse prüfen';
    text.dispatchEvent(new Event('input'));
    form.dispatchEvent(new Event('submit'));
    await ruhe();

    expect(invoke).toHaveBeenCalledWith(
      mangelErfassen,
      expect.objectContaining({
        mandant: 'demo',
        body: expect.objectContaining({ fahrzeugId: 'f1', text: 'Bremse prüfen' }),
      }),
    );
  });
});
