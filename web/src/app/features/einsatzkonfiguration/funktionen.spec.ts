import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { einsatzkonfigurationAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatzkonfiguration-abfragen';
import { funktionenSpeichern } from '../../core/api/generiert/fn/einsatzkonfiguration/funktionen-speichern';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Funktionen } from './funktionen';

const TYP = { id: 't1', name: 'Wasserrettung', farbe: '#ff0000', funktionenAus: ['voice'] };
const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('Funktionen', () => {
  async function erzeugen() {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === einsatzkonfigurationAbfragen
        ? { einsatztypen: [TYP], funktionen: ['area', 'voice'] }
        : undefined,
    );
    TestBed.configureTestingModule({
      imports: [
        Funktionen,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        { provide: Api, useValue: { invoke } },
        { provide: OrganisationKontext, useValue: { kennung: signal('demo') } },
      ],
    });
    const fixture = TestBed.createComponent(Funktionen);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt je Funktion und Typ ein Kästchen, ausgeschaltete ohne Haken', async () => {
    const { fixture } = await erzeugen();
    const kaestchen = fixture.nativeElement.querySelectorAll(
      'input[type=checkbox]',
    ) as NodeListOf<HTMLInputElement>;

    expect([...kaestchen].map((k) => k.checked)).toEqual([true, false]);
  });

  it('schaltet eine Funktion aus und speichert die Liste der ausgeschalteten', async () => {
    const { fixture, invoke } = await erzeugen();
    const erstes = fixture.nativeElement.querySelector('input[type=checkbox]') as HTMLInputElement;
    erstes.checked = false;
    erstes.dispatchEvent(new Event('change'));
    await ruhe();

    expect(invoke).toHaveBeenCalledWith(funktionenSpeichern, {
      mandant: 'demo',
      id: 't1',
      body: ['voice', 'area'],
    });
  });
});
