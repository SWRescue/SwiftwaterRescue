import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it } from 'vitest';
import { EinsatzMessstationenDto } from '../../core/api/generiert/models/einsatz-messstationen-dto';
import { Pegel, neueWarnungen, warnungText } from './pegel';

const t = (k: string, p?: Record<string, unknown>) => `${k} ${JSON.stringify(p ?? {})}`;

describe('Pegel', () => {
  it('beschreibt Warnungen mit Werten und Zeitraum', () => {
    const w = { von: 100, bis: 125, seit: '2026-12-12T10:00:00Z', zeit: '2026-12-12T10:20:00Z' };
    expect(warnungText({ ...w, art: 'abfluss' }, t)).toBe(
      'umwelt.warnung.abfluss {"von":"100.0","bis":"125.0","prozent":25,"minuten":20}',
    );
    expect(warnungText({ ...w, art: 'pegel', von: 522.4, bis: 522.52 }, t)).toBe(
      'umwelt.warnung.pegel {"cm":12,"minuten":20}',
    );
    expect(warnungText({ ...w, art: 'gefahrenstufe', von: 2, bis: 3 }, t)).toBe(
      'umwelt.warnung.gefahrenstufe {"von":2,"bis":3}',
    );
    const jetzt = Date.parse('2026-12-12T11:10:00Z');
    expect(neueWarnungen([{ zeit: '2026-12-12T10:20:00Z' }], jetzt)).toHaveLength(1);
    expect(neueWarnungen([{ zeit: '2026-12-12T10:00:00Z' }], jetzt)).toHaveLength(0);
  });

  it('zeigt Warnungen, Schwallbetriebe und überwachte Stationen', () => {
    TestBed.configureTestingModule({
      imports: [
        Pegel,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
    });
    const fixture = TestBed.createComponent(Pegel);
    const daten: EinsatzMessstationenDto = {
      stationen: [],
      protokoll: [],
      abgerufen: '2026-12-12T10:20:00Z',
      erreichbar: true,
      ueberwachung: {
        an: true,
        geprueft: '2026-12-12T10:20:00Z',
        warnungen: [
          {
            stationId: '2030',
            name: 'Aare, Thun',
            art: 'abfluss',
            von: 80,
            bis: 100,
            seit: '2026-12-12T10:00:00Z',
            zeit: '2026-12-12T10:20:00Z',
            flussaufwaerts: true,
          },
        ],
        stationen: [
          { id: '2135', name: 'Aare, Bern', flussaufwaerts: false },
          { id: '2030', name: 'Aare, Thun', flussaufwaerts: true },
        ],
        schwallbetriebe: [
          { id: 's1', name: 'KW Mühleberg', distanzM: 14000, breite: 46.97, laenge: 7.27 },
        ],
      },
    };
    fixture.componentRef.setInput('daten', daten);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('[data-test="pegel-warnung"]')?.textContent).toContain('Aare, Thun');
    expect(el.querySelector('[data-test="pegel-warnung"]')?.textContent).toContain(
      'umwelt.flussaufwaerts',
    );
    expect(el.querySelector('[data-test="schwallbetriebe"]')?.textContent).toContain('14.0 km');
    expect(el.querySelector('[data-test="pegel-ueberwacht"]')).not.toBeNull();
  });
});
