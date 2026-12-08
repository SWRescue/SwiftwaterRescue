import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { aufzeichnungLoeschen } from '../../core/api/generiert/fn/einsatz/aufzeichnung-loeschen';
import { aufzeichnungenAbfragen } from '../../core/api/generiert/fn/einsatz/aufzeichnungen-abfragen';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Aufzeichnungen } from './aufzeichnungen';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('Aufzeichnungen', () => {
  async function erzeugen(loeschen: boolean) {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === aufzeichnungenAbfragen
        ? [
            {
              id: 'e1',
              meldung: 'Person in der Reuss',
              typname: 'Einsatz',
              typfarbe: '#ff0000',
              alarmzeit: '2026-05-01T10:00:00Z',
              beendet: '2026-05-01T12:00:00Z',
              aufzeichnung: 'Aus',
            },
          ]
        : null,
    );
    TestBed.configureTestingModule({
      imports: [
        Aufzeichnungen,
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
          useValue: {
            kennung: signal('demo'),
            darf: (r: string) => signal(r !== 'purge' || loeschen),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(Aufzeichnungen);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt die aufgezeichneten Einsätze mit Link zum Replay', async () => {
    const { fixture } = await erzeugen(false);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="aufzeichnungen"]')?.textContent).toContain(
      'Person in der Reuss',
    );
    expect(el.querySelector('[data-test="replay-oeffnen"]')).not.toBeNull();
    expect(el.querySelector('[data-test="aufzeichnung-loeschen"]')).toBeNull();
  });

  it('löscht erst nach dem zweiten Klick', async () => {
    const { fixture, invoke } = await erzeugen(true);
    const knopf = () =>
      fixture.nativeElement.querySelector(
        '[data-test="aufzeichnung-loeschen"]',
      ) as HTMLButtonElement;
    knopf().click();
    await ruhe();
    expect(invoke).not.toHaveBeenCalledWith(aufzeichnungLoeschen, expect.anything());
    fixture.detectChanges();
    knopf().click();
    await ruhe();
    expect(invoke).toHaveBeenCalledWith(aufzeichnungLoeschen, { mandant: 'demo', id: 'e1' });
  });
});
