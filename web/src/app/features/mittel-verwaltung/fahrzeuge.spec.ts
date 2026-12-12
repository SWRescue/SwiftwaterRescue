import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { fahrzeugAnlegen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeug-anlegen';
import { fahrzeugverwaltungAbfragen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeugverwaltung-abfragen';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Fahrzeugverwaltung } from './fahrzeuge';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('Fahrzeugverwaltung', () => {
  async function erzeugen() {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === fahrzeugverwaltungAbfragen
        ? {
            arten: [
              {
                id: 'a1',
                name: 'Boot',
                symbol: null,
                nimmtPersonen: true,
                wasserfahrzeug: true,
                aktiv: true,
                reihenfolge: 0,
                gesamtMax: null,
                aufnahmen: [],
              },
            ],
            einstellungen: {
              standardUuid: 'f7826da6-4fa2-4e98-8024-bc5b71e0893e',
              weitereUuids: [],
              sichtEinsatz: 'alle',
              sichtOhneEinsatz: 'recht',
              blassMin: 10,
              abstandEinsatzS: 30,
              ausserhalbErlaubt: false,
              abstandAusserhalbMin: 15,
              automatik: true,
              personenImFahrzeug: true,
              insassenRssi: -60,
              oeffentlich: false,
            },
            fahrzeuge: [
              {
                id: 'f1',
                name: 'Rettungsboot 1',
                artId: 'a1',
                kuerzel: 'RB1',
                farbe: '#1565c0',
                beschreibung: null,
                uuid: null,
                major: 1,
                minor: 2,
                mac: null,
                reihenfolge: 0,
                gesamtMax: null,
                traegerId: null,
                breite: null,
                laenge: null,
                gesehen: null,
                batterieProzent: null,
                nichtEinsatzbereit: null,
                offeneMaengel: 1,
              },
            ],
          }
        : {},
    );
    TestBed.configureTestingModule({
      imports: [
        Fahrzeugverwaltung,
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
    const fixture = TestBed.createComponent(Fahrzeugverwaltung);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt die Fahrzeuge mit Art', async () => {
    const { fixture } = await erzeugen();
    const tabelle = fixture.nativeElement.querySelector('[data-test="fahrzeuge"]');
    expect(tabelle.textContent).toContain('Rettungsboot 1');
    expect(tabelle.textContent).toContain('Boot');
  });

  it('legt ein Fahrzeug an', async () => {
    const { fixture, invoke } = await erzeugen();
    fixture.nativeElement.querySelector('[data-test="fahrzeug-neu"]').click();
    fixture.detectChanges();
    await fixture.whenStable();
    const form = fixture.nativeElement.querySelector('[data-test="fahrzeug-form"]');
    const name = form.querySelector('input[name="name"]') as HTMLInputElement;
    name.value = 'Anhänger';
    name.dispatchEvent(new Event('input'));
    form.dispatchEvent(new Event('submit'));
    await ruhe();

    expect(invoke).toHaveBeenCalledWith(
      fahrzeugAnlegen,
      expect.objectContaining({
        mandant: 'demo',
        body: expect.objectContaining({ name: 'Anhänger', artId: 'a1' }),
      }),
    );
  });
});
