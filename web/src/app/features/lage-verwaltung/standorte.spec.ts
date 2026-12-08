import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { standortAnlegen } from '../../core/api/generiert/fn/lage-verwaltung/standort-anlegen';
import { standorteVerwalten } from '../../core/api/generiert/fn/lage-verwaltung/standorte-verwalten';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { umschalten } from './lage-einstellungen';
import { FesteStandorte, zeilenLesen } from './standorte';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('zeilenLesen', () => {
  it('liest Breite, Länge und Notiz je Zeile', () => {
    expect(zeilenLesen('47.1, 8.2\n\n46.5;7.4 Zufahrt Süd')).toEqual([
      { p: [47.1, 8.2], notiz: null },
      { p: [46.5, 7.4], notiz: 'Zufahrt Süd' },
    ]);
  });

  it('lehnt ungültige Zeilen ab', () => {
    expect(zeilenLesen('47.1')).toBeNull();
    expect(zeilenLesen('95, 8')).toBeNull();
    expect(zeilenLesen('a, b')).toBeNull();
  });
});

describe('umschalten', () => {
  it('fügt hinzu und entfernt ohne Doppel', () => {
    expect(umschalten(['a'], 'a', true)).toEqual(['a']);
    expect(umschalten(['a'], 'b', true)).toEqual(['a', 'b']);
    expect(umschalten(['a', 'b'], 'a', false)).toEqual(['b']);
  });
});

describe('FesteStandorte', () => {
  async function erzeugen() {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === standorteVerwalten
        ? {
            kategorien: [{ id: 'k1', name: 'Wehre', eingeblendet: true, sortierung: 0 }],
            eigenschaften: [],
            standorte: [
              {
                id: 's1',
                name: 'Wehr Au',
                kategorieId: 'k1',
                form: 'Punkt',
                punkte: [[47, 8]],
                breite: 47,
                laenge: 8,
                eigenschaften: [],
                navigation: [],
                aktiv: true,
                farbe: null,
                kuerzel: null,
                beschreibung: null,
                quelle: null,
                sortierung: 0,
              },
            ],
          }
        : {},
    );
    TestBed.configureTestingModule({
      imports: [
        FesteStandorte,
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
    const fixture = TestBed.createComponent(FesteStandorte);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt die Standorte je Kategorie', async () => {
    const { fixture } = await erzeugen();
    const tabelle = fixture.nativeElement.querySelector('[data-test="standorte-k1"]');
    expect(tabelle.textContent).toContain('Wehr Au');
  });

  it('legt einen Punkt mit den eingegebenen Koordinaten an', async () => {
    const { fixture, invoke } = await erzeugen();
    fixture.nativeElement.querySelector('[data-test="standort-neu"]').click();
    fixture.detectChanges();
    await fixture.whenStable();
    const form = fixture.nativeElement.querySelector('[data-test="standort-form"]');
    const name = form.querySelector('input[name="name"]') as HTMLInputElement;
    name.value = 'Brücke';
    name.dispatchEvent(new Event('input'));
    const punkte = form.querySelector('[data-test="punkte"]') as HTMLTextAreaElement;
    punkte.value = '47.2, 8.3';
    punkte.dispatchEvent(new Event('input'));
    form.dispatchEvent(new Event('submit'));
    await ruhe();

    expect(invoke).toHaveBeenCalledWith(
      standortAnlegen,
      expect.objectContaining({
        mandant: 'demo',
        body: expect.objectContaining({ name: 'Brücke', form: 'Punkt', punkte: [[47.2, 8.3]] }),
      }),
    );
  });
});
