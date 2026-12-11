import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it } from 'vitest';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { IchDto } from '../../core/api/generiert/models/ich-dto';
import { SysteminfoService } from '../../core/plattform/systeminfo.service';
import { Start } from './start';
import de from '../../../../public/i18n/de.json';

async function erstelle(abfragen: () => Promise<unknown>, ich: IchDto | null = null) {
  TestBed.configureTestingModule({
    imports: [
      Start,
      TranslocoTestingModule.forRoot({
        langs: { de },
        translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
      }),
    ],
    providers: [
      provideHttpClient(),
      provideRouter([]),
      { provide: SysteminfoService, useValue: { abfragen } },
      { provide: SitzungService, useValue: { ich: signal(ich), bereit: signal(true) } },
    ],
  });
  const fixture = TestBed.createComponent(Start);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Start', () => {
  it('zeigt Version und Stand der API', async () => {
    const element = await erstelle(() =>
      Promise.resolve({
        name: 'Swiftwater Rescue',
        version: '0.1.0',
        kennung: 'k1',
        apiStufe: 1,
        stand: '0.1.0+3.abc1234 · Test',
        serverzeit: '',
        sprachen: ['de'],
      }),
    );

    const info = element.querySelector('[data-test="systeminfo"]');
    expect(info?.textContent).toContain('0.1.0');
    expect(info?.textContent).toContain('abc1234 · Test');
  });

  it('meldet, wenn die API nicht erreichbar ist', async () => {
    const element = await erstelle(() => Promise.reject(new Error('offline')));

    expect(element.querySelector('[data-test="api-fehler"]')?.textContent).toContain(
      de.start.api_nicht_erreichbar,
    );
  });

  it('zeigt angemeldet die Organisationen und offene Einladungen', async () => {
    const element = await erstelle(() => Promise.reject(new Error('offline')), {
      id: 'k1',
      anmeldename: 'anna',
      name: 'Anna',
      email: null,
      istPlattformAdministrator: false,
      geschwindigkeit: null,
      profilbild: null,
      sprache: null,
      passwortWechselNoetig: false,
      zweiFaktorAktiv: false,
      organisationen: [
        { id: 'o1', kennung: 'sg', name: 'SG Aare', eingeladen: false, zweiFaktorNoetig: false },
        { id: 'o2', kennung: 'zh', name: 'SG Limmat', eingeladen: true, zweiFaktorNoetig: false },
      ],
    });

    const liste = element.querySelector('[data-test="organisationen"]');
    expect(liste?.textContent).toContain('SG Aare');
    expect(liste?.textContent).not.toContain('SG Limmat');
    expect(element.querySelector('[data-test="einladungen"]')?.textContent).toContain('1');
  });
});
