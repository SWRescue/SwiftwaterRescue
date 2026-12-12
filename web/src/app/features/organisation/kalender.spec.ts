import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { Kalender } from './kalender';
import { OrganisationKontext } from './organisation-kontext';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('Kalender', () => {
  async function erzeugen() {
    const jetzt = new Date();
    const zeit = (h: number) =>
      new Date(jetzt.getFullYear(), jetzt.getMonth(), 15, h).toISOString();
    const invoke = vi.fn(async () => [
      {
        art: 'einsatz',
        kontoId: 'k',
        von: zeit(8),
        bis: zeit(10),
        text: 'Person im Wasser',
        bemerkung: null,
        stand: null,
        bezug: 'e1',
      },
      {
        art: 'uebung',
        kontoId: 'k',
        von: zeit(12),
        bis: null,
        text: 'Herbstübung',
        bemerkung: null,
        stand: 'angemeldet',
        bezug: 'p1',
      },
      {
        art: 'fahrzeugkontrolle',
        kontoId: 'k',
        von: zeit(14),
        bis: null,
        text: 'Boot 1: Motor',
        bemerkung: null,
        stand: 'ueberfaellig',
        bezug: 'f1',
      },
    ]);
    TestBed.configureTestingModule({
      imports: [
        Kalender,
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
          useValue: { kennung: signal('demo'), darf: () => signal(false) },
        },
      ],
    });
    const fixture = TestBed.createComponent(Kalender);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return fixture;
  }

  it('zeigt Einsätze, Übungen und Fahrzeugkontrollen mit Stand', async () => {
    const el: HTMLElement = (await erzeugen()).nativeElement;
    const liste = el.querySelector('[data-test="kalender-liste"]')!;
    expect(liste.querySelectorAll('li')).toHaveLength(3);
    expect(liste.textContent).toContain('Person im Wasser');
    expect(liste.textContent).toContain('Herbstübung');
    expect(liste.textContent).toContain('kalender.stand.ueberfaellig');
    expect(liste.querySelector('a')?.getAttribute('href')).toContain('meine-einsaetze/e1');
  });

  it('blendet Kategorien aus', async () => {
    const fixture = await erzeugen();
    const el: HTMLElement = fixture.nativeElement;
    const boxen = el.querySelectorAll<HTMLInputElement>('[data-test="kalender-arten"] input');
    expect(boxen).toHaveLength(6);
    boxen[3].click();
    fixture.detectChanges();
    const liste = el.querySelector('[data-test="kalender-liste"]')!;
    expect(liste.querySelectorAll('li')).toHaveLength(2);
    expect(liste.textContent).not.toContain('Person im Wasser');
  });
});
