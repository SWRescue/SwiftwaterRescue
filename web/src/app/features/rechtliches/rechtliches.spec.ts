import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { rechtlicheSeiteAbfragen } from '../../core/api/generiert/fn/verwaltung/rechtliche-seite-abfragen';
import { Rechtliches, nachBereich, sichererLink } from './rechtliches';
import { LOGO_MAX_BYTES, logoPruefen } from './rechtliches-verwaltung';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));
const quelle = (bereich: string, name: string) => ({
  bereich,
  name,
  quellenangabe: null,
  link: null,
  lizenz: null,
});

describe('Rechtliches', () => {
  it('ordnet Datenquellen nach Bereich, unbekannte am Ende', () => {
    const gruppen = nachBereich([
      quelle('hydro', 'BAFU'),
      quelle('neu', 'X'),
      quelle('karte', 'swisstopo'),
      quelle('karte', 'OSM'),
    ]);
    expect(gruppen.map((g) => g.bereich)).toEqual(['karte', 'hydro', 'neu']);
    expect(gruppen[0].quellen.map((q) => q.name)).toEqual(['swisstopo', 'OSM']);
  });

  it('lässt nur http(s)-Links zu', () => {
    expect(sichererLink('https://a.ch')).toBe('https://a.ch');
    expect(sichererLink('javascript:alert(1)')).toBeNull();
    expect(sichererLink(null)).toBeNull();
  });

  it('prüft Art und Grösse des Logos', () => {
    expect(logoPruefen({ type: 'image/png', size: 1000 })).toBeNull();
    expect(logoPruefen({ type: 'image/svg+xml', size: 1000 })).toBe(
      'fehler.rechtliches.logo_ungueltig',
    );
    expect(logoPruefen({ type: 'image/jpeg', size: LOGO_MAX_BYTES + 1 })).toBe(
      'rechtliches.logo_zu_gross',
    );
  });

  async function erzeugen(mandant?: string) {
    const invoke = vi.fn(async (fn: unknown) =>
      fn === rechtlicheSeiteAbfragen
        ? {
            angaben: {
              name: 'Rettung See',
              adresse: 'Seestrasse 1',
              kontakt: null,
              verantwortlich: null,
              datenschutzkontakt: 'ds@see.ch',
              hosting: 'Schweiz',
              zusatzImpressum: null,
              zusatzDatenschutz: null,
              logo: 'data:image/png;base64,AAAA',
            },
            quellen: [quelle('karte', 'swisstopo')],
            geaendert: '2026-12-01T10:00:00Z',
            fristen: [{ typname: 'Fluss', stufe: 'anzeige', tageEinsatz: 30, tageUebung: null }],
          }
        : { name: 'Rettung See', kennung: 'see' },
    );
    TestBed.configureTestingModule({
      imports: [
        Rechtliches,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [provideRouter([]), { provide: Api, useValue: { invoke } }],
    });
    const fixture = TestBed.createComponent(Rechtliches);
    if (mandant) {
      fixture.componentRef.setInput('mandant', mandant);
    }
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt ohne Organisation nur die allgemeinen Teile', async () => {
    const { fixture, invoke } = await erzeugen();
    const el: HTMLElement = fixture.nativeElement;
    expect(invoke).not.toHaveBeenCalled();
    expect(el.querySelector('[data-test="einschraenkungen"]')).not.toBeNull();
    expect(el.querySelector('[data-test="impressum"]')).toBeNull();
  });

  it('zeigt mit Organisation deren Angaben, Logo und Datenquellen', async () => {
    const { fixture } = await erzeugen('see');
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="impressum"]')?.textContent).toContain('Seestrasse 1');
    expect(el.querySelector('[data-test="logo"]')).not.toBeNull();
    expect(el.querySelector('[data-test="quellen-karte"]')?.textContent).toContain('swisstopo');
    expect(el.querySelector('[data-test="datenschutzkontakt"]')?.textContent).toContain(
      'ds@see.ch',
    );
    expect(el.querySelector('[data-test="fristen"]')?.textContent).toContain('Fluss');
  });
});
