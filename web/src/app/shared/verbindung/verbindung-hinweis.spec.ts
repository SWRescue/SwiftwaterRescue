import { HttpHeaders, HttpRequest, HttpResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { describe, expect, it } from 'vitest';
import { Pwa, istNativeApp, offlineInterceptor, systemSymboleSetzen } from '../../core/pwa/pwa';
import { VerbindungHinweis } from './verbindung-hinweis';

describe('PWA', () => {
  function erzeugen() {
    TestBed.configureTestingModule({
      imports: [
        VerbindungHinweis,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
    });
    const fixture = TestBed.createComponent(VerbindungHinweis);
    fixture.detectChanges();
    return { fixture, pwa: TestBed.inject(Pwa) };
  }

  it('zeigt den Hinweis nur für Antworten aus dem Zwischenspeicher', () => {
    const { fixture, pwa } = erzeugen();
    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('[data-test="offline"]')).toBeNull();

    const antwort = (kopf?: string) =>
      TestBed.runInInjectionContext(() =>
        offlineInterceptor(new HttpRequest('GET', '/api/t/a/einsaetze'), () =>
          of(
            new HttpResponse({
              headers: kopf ? new HttpHeaders({ 'X-Sw-Offline': kopf }) : new HttpHeaders(),
            }),
          ),
        ).subscribe(),
      );
    antwort('2026-12-12T08:00:00Z');
    fixture.detectChanges();
    expect(pwa.offlineSeit()?.toISOString()).toBe('2026-12-12T08:00:00.000Z');
    expect(element.querySelector('[data-test="offline"]')?.textContent).toContain(
      'pwa.offline_stand',
    );

    antwort();
    fixture.detectChanges();
    expect(pwa.offlineSeit()).toBeNull();
    expect(element.querySelector('[data-test="offline"]')).toBeNull();
  });

  it('erkennt die native App an der Browserkennung', () => {
    expect(istNativeApp('Mozilla/5.0 SwiftwaterRescueApp/1.4.0')).toBe(true);
    expect(istNativeApp('Mozilla/5.0 Chrome/140')).toBe(false);
  });

  it('wählt Manifest und Symbol je System', () => {
    const dokument = document.implementation.createHTMLDocument();
    dokument.head.innerHTML =
      '<link rel="manifest" href="manifest.webmanifest"><link rel="apple-touch-icon" href="img/prod/apple-touch-icon.png">';
    systemSymboleSetzen('test', dokument);
    expect(dokument.querySelector('link[rel="manifest"]')?.getAttribute('href')).toBe(
      'manifest-test.webmanifest',
    );
    expect(dokument.querySelector('link[rel="apple-touch-icon"]')?.getAttribute('href')).toBe(
      'img/test/apple-touch-icon.png',
    );
  });
});
