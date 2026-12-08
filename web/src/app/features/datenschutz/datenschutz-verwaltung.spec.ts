import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { personenAbfragen } from '../../core/api/generiert/fn/organisation/personen-abfragen';
import { datenschutzverlaufAbfragen } from '../../core/api/generiert/fn/verwaltung/datenschutzverlauf-abfragen';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { DatenschutzVerwaltung, dateiname } from './datenschutz-verwaltung';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('DatenschutzVerwaltung', () => {
  it('liest den Dateinamen aus dem Kopf und lässt nur sichere Namen zu', () => {
    expect(dateiname('attachment; filename=datenexport-2026-12-08.zip', 'x')).toBe(
      'datenexport-2026-12-08.zip',
    );
    expect(dateiname("attachment; filename*=UTF-8''auszug-max.pdf", 'x')).toBe('auszug-max.pdf');
    expect(dateiname('attachment; filename="../boese"', 'ersatz.pdf')).toBe('ersatz.pdf');
    expect(dateiname(null, 'ersatz.zip')).toBe('ersatz.zip');
  });

  async function erzeugen(rechte: string[]) {
    const invoke = vi.fn(async (fn: unknown) => {
      if (fn === personenAbfragen) {
        return [
          { kontoId: 'k2', name: 'Zora', anmeldename: 'zora', status: 'Aktiv' },
          { kontoId: 'k1', name: 'Anna', anmeldename: 'anna', status: 'Aktiv' },
        ];
      }
      if (fn === datenschutzverlaufAbfragen) {
        return [
          {
            id: 'v1',
            zeit: '2026-12-08T10:00:00Z',
            art: 'person',
            format: 'zip',
            dateien: true,
            erstelltVon: 'k1',
            erstelltVonName: 'Anna',
            betroffen: 'k2',
            betroffenName: 'Zora',
          },
        ];
      }
      return null;
    });
    TestBed.configureTestingModule({
      imports: [
        DatenschutzVerwaltung,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Api, useValue: { invoke } },
        {
          provide: OrganisationKontext,
          useValue: { kennung: signal('demo'), darf: (r: string) => signal(rechte.includes(r)) },
        },
      ],
    });
    const fixture = TestBed.createComponent(DatenschutzVerwaltung);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke };
  }

  it('zeigt Auszug mit sortierten Personen, Verlauf und ohne Recht keinen Export', async () => {
    const { fixture, invoke } = await erzeugen(['dsar']);
    const el: HTMLElement = fixture.nativeElement;
    const optionen = [...el.querySelectorAll('[data-test="person"] option')].map((o) =>
      o.textContent?.trim(),
    );
    expect(optionen).toEqual(['–', 'Anna (anna)', 'Zora (zora)']);
    expect(el.querySelector('[data-test="export-zip"]')).toBeNull();
    expect(el.querySelector('[data-test="verlauf"]')?.textContent).toContain('Zora');
    expect(
      (el.querySelector('[data-test="auszug-pdf"]') as HTMLButtonElement).disabled,
    ).toBeTruthy();
    expect(invoke).toHaveBeenCalledWith(personenAbfragen, { mandant: 'demo' });
  });

  it('lädt den Export der Organisation mit Dateien über POST', async () => {
    const { fixture } = await erzeugen(['dsar_org']);
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="person"]')).toBeNull();
    const haken = el.querySelector('[data-test="dateien"]') as HTMLInputElement;
    haken.click();
    fixture.detectChanges();
    URL.createObjectURL = vi.fn(() => 'blob:x');
    URL.revokeObjectURL = vi.fn();
    (el.querySelector('[data-test="export-zip"]') as HTMLButtonElement).click();
    const http = TestBed.inject(HttpTestingController);
    const anfrage = http.expectOne((r) =>
      r.url.endsWith('/api/t/demo/verwaltung/datenschutz/export?format=zip&dateien=true'),
    );
    expect(anfrage.request.method).toBe('POST');
    anfrage.flush(new Blob(['PK']), {
      headers: { 'Content-Disposition': 'attachment; filename=datenexport.zip' },
    });
    await ruhe();
    expect(URL.createObjectURL).toHaveBeenCalled();
  });
});
