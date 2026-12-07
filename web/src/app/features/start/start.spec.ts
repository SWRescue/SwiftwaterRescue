import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it } from 'vitest';
import { SysteminfoService } from '../../core/plattform/systeminfo.service';
import { Start } from './start';
import de from '../../../../public/i18n/de.json';

async function erstelle(abfragen: () => Promise<unknown>) {
  TestBed.configureTestingModule({
    imports: [
      Start,
      TranslocoTestingModule.forRoot({
        langs: { de },
        translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
      }),
    ],
    providers: [provideHttpClient(), { provide: SysteminfoService, useValue: { abfragen } }],
  });
  const fixture = TestBed.createComponent(Start);
  await fixture.whenStable();
  return fixture.nativeElement as HTMLElement;
}

describe('Start', () => {
  it('zeigt Version und Umgebung der API', async () => {
    const element = await erstelle(() =>
      Promise.resolve({
        name: 'Swiftwater Rescue',
        version: '0.1.0',
        umgebung: 'Test',
        serverzeit: '',
        sprachen: ['de'],
      }),
    );

    const info = element.querySelector('[data-test="systeminfo"]');
    expect(info?.textContent).toContain('0.1.0');
    expect(info?.textContent).toContain('Test');
  });

  it('meldet, wenn die API nicht erreichbar ist', async () => {
    const element = await erstelle(() => Promise.reject(new Error('offline')));

    expect(element.querySelector('[data-test="api-fehler"]')?.textContent).toContain(
      de.start.api_nicht_erreichbar,
    );
  });
});
