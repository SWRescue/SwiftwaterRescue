import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { Anmelden } from './anmelden';
import de from '../../../../public/i18n/de.json';

async function erstelle(sitzung: Partial<SitzungService>, ziel?: string) {
  TestBed.configureTestingModule({
    imports: [
      Anmelden,
      TranslocoTestingModule.forRoot({
        langs: { de },
        translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
      }),
    ],
    providers: [provideRouter([]), { provide: SitzungService, useValue: sitzung }],
  });
  const fixture = TestBed.createComponent(Anmelden);
  if (ziel) {
    fixture.componentRef.setInput('ziel', ziel);
  }
  const navigieren = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
  await fixture.whenStable();
  const element = fixture.nativeElement as HTMLElement;
  const eingeben = async (selektor: string, wert: string) => {
    const feld = element.querySelector<HTMLInputElement>(selektor)!;
    feld.value = wert;
    feld.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  };
  const absenden = async (formular: string) => {
    element
      .querySelector<HTMLFormElement>(`[data-test="${formular}"]`)!
      .dispatchEvent(new Event('submit'));
    await fixture.whenStable();
  };
  return { element, eingeben, absenden, navigieren };
}

describe('Anmelden', () => {
  it('meldet an und geht zum Ziel', async () => {
    const anmelden = vi.fn().mockResolvedValue({ art: 'angemeldet' });
    const seite = await erstelle({ anmelden }, '/konto');

    await seite.eingeben('input[name="anmeldename"]', ' anna ');
    await seite.eingeben('input[name="passwort"]', 'geheim');
    await seite.absenden('anmelden');

    expect(anmelden).toHaveBeenCalledWith('anna', 'geheim');
    expect(seite.navigieren).toHaveBeenCalledWith('/konto');
  });

  it('folgt keinem Ziel ausserhalb der Anwendung', async () => {
    const seite = await erstelle(
      { anmelden: vi.fn().mockResolvedValue({ art: 'angemeldet' }) },
      '//boese.example',
    );

    await seite.absenden('anmelden');

    expect(seite.navigieren).toHaveBeenCalledWith('/');
  });

  it('fragt den zweiten Faktor ab', async () => {
    const zweiFaktor = vi.fn().mockResolvedValue(undefined);
    const seite = await erstelle({
      anmelden: vi.fn().mockResolvedValue({ art: 'zweiFaktor', vorgang: 'v1' }),
      zweiFaktor,
    });

    await seite.absenden('anmelden');
    await seite.eingeben('input[name="code"]', '123 456');
    await seite.absenden('zwei-faktor');

    expect(zweiFaktor).toHaveBeenCalledWith('v1', '123456');
    expect(seite.navigieren).toHaveBeenCalledWith('/');
  });

  it('zeigt den Fehler des Servers übersetzt', async () => {
    const fehler = new HttpErrorResponse({
      status: 401,
      error: { code: 'anmeldung.fehlgeschlagen' },
    });
    const seite = await erstelle({ anmelden: vi.fn().mockRejectedValue(fehler) });

    await seite.absenden('anmelden');

    expect(seite.element.querySelector('[data-test="fehler"]')?.textContent).toContain(
      de.fehler.anmeldung.fehlgeschlagen,
    );
  });
});
