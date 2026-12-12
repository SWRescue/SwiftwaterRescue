import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { beforeEach, describe, expect, it } from 'vitest';
import { Bereich, NAV_SCHLUESSEL, Verwaltungsnavigation } from './verwaltungsnavigation';

const BEREICHE: Bereich[] = [
  { pfad: '.', titel: 'uebersicht', kategorie: 'allgemein' },
  { pfad: 'mitglieder', titel: 'mitglieder', kategorie: 'personen' },
  { pfad: 'rollen', titel: 'rollen', kategorie: 'personen' },
  { pfad: 'applog', titel: 'applog', kategorie: 'system' },
];

function erstellen() {
  TestBed.configureTestingModule({
    imports: [
      Verwaltungsnavigation,
      TranslocoTestingModule.forRoot({
        langs: {
          de: {
            uebersicht: 'Übersicht',
            mitglieder: 'Personen',
            rollen: 'Benutzerrollen',
            applog: 'Applikationslog',
          },
        },
        translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
      }),
    ],
    providers: [provideRouter([])],
  });
  const f = TestBed.createComponent(Verwaltungsnavigation);
  f.componentRef.setInput('bereiche', BEREICHE);
  f.detectChanges();
  return f;
}

describe('Verwaltungsnavigation', () => {
  beforeEach(() => localStorage.removeItem(NAV_SCHLUESSEL));

  it('gliedert nach Kategorien mit Anzahl; Kategorien mit einem Bereich als Link', () => {
    const el = erstellen().nativeElement as HTMLElement;
    const personen = el.querySelector('[data-test="kat-personen"]');
    expect(personen?.querySelector('.anzahl')?.textContent?.trim()).toBe('2');
    expect(el.querySelector('[data-test="kat-system"]')).toBeNull();
    expect(el.querySelector('a.direkt[href$="/applog"]')).not.toBeNull();
    expect(el.querySelectorAll('select option')).toHaveLength(4);
  });

  it('merkt von Hand aufgeklappte Kategorien im Gerät', () => {
    localStorage.setItem(NAV_SCHLUESSEL, JSON.stringify(['personen']));
    const el = erstellen().nativeElement as HTMLElement;
    const d = el.querySelector<HTMLDetailsElement>('[data-test="kat-personen"]');
    expect(d?.open).toBe(true);
  });

  it('sucht Bereiche nach Titel', () => {
    const f = erstellen();
    const el = f.nativeElement as HTMLElement;
    const suche = el.querySelector<HTMLInputElement>('[data-test="nav-suche"]')!;
    suche.value = 'rollen';
    suche.dispatchEvent(new Event('input'));
    f.detectChanges();
    const treffer = el.querySelectorAll('.treffer a');
    expect(treffer).toHaveLength(1);
    expect(treffer[0].textContent?.trim()).toBe('Benutzerrollen');
  });
});
