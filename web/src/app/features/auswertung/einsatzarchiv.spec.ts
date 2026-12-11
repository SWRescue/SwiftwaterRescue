import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { EinsatzarchivInfoDto } from '../../core/api/generiert/models/einsatzarchiv-info-dto';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Einsatzarchiv } from './einsatzarchiv';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

describe('Einsatzarchiv', () => {
  async function erzeugen(info: EinsatzarchivInfoDto) {
    const invoke = vi.fn(async () => info);
    TestBed.configureTestingModule({
      imports: [
        Einsatzarchiv,
        TranslocoTestingModule.forRoot({
          langs: { de: {} },
          translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
        }),
      ],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: Api, useValue: { invoke } },
        {
          provide: OrganisationKontext,
          useValue: { kennung: signal('demo'), darf: () => signal(true) },
        },
      ],
    });
    const fixture = TestBed.createComponent(Einsatzarchiv);
    fixture.componentRef.setInput('einsatzId', 'e1');
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    await fixture.whenStable();
    return { fixture, invoke, el: fixture.nativeElement as HTMLElement };
  }

  it('ohne Sicherung nur der aktuelle Stand; anonym wählbar', async () => {
    const { fixture, el } = await erzeugen({ anonymisiert: false, sicherung: null });
    const sicherung = el.querySelector('[data-test="archiv-sicherung"]') as HTMLInputElement;
    expect(sicherung.disabled).toBe(true);
    const anonym = el.querySelector('[data-test="archiv-anonym"]') as HTMLInputElement;
    expect(anonym.disabled).toBe(false);
    anonym.click();
    fixture.detectChanges();

    URL.createObjectURL = vi.fn(() => 'blob:x');
    URL.revokeObjectURL = vi.fn();
    (el.querySelector('[data-test="archiv-laden"]') as HTMLButtonElement).click();
    const http = TestBed.inject(HttpTestingController);
    const anfrage = http.expectOne((r) =>
      r.url.endsWith(
        '/api/t/demo/verwaltung/einsaetze/e1/archiv?quelle=aktuell&anonym=true&sprache=de',
      ),
    );
    expect(anfrage.request.method).toBe('POST');
    anfrage.flush(new Blob(['PK']), {
      headers: {
        'Content-Disposition': 'attachment; filename=Einsatzarchiv_2026-12-01_Einsatz.zip',
      },
    });
    await ruhe();
    expect(URL.createObjectURL).toHaveBeenCalled();
  });

  it('anonymisierter Einsatz: aktueller Stand immer anonym, Sicherung mit Namen', async () => {
    const { fixture, el } = await erzeugen({
      anonymisiert: true,
      sicherung: '2026-12-05T10:00:00Z',
    });
    const anonym = el.querySelector('[data-test="archiv-anonym"]') as HTMLInputElement;
    expect(anonym.disabled).toBe(true);
    expect(anonym.checked).toBe(true);
    expect(el.querySelector('[data-test="archiv-immer-anonym"]')).not.toBeNull();

    (el.querySelector('[data-test="archiv-sicherung"]') as HTMLInputElement).click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(anonym.disabled).toBe(false);
    expect(el.querySelector('[data-test="archiv-immer-anonym"]')).toBeNull();

    URL.createObjectURL = vi.fn(() => 'blob:x');
    URL.revokeObjectURL = vi.fn();
    (el.querySelector('[data-test="archiv-laden"]') as HTMLButtonElement).click();
    const http = TestBed.inject(HttpTestingController);
    http
      .expectOne((r) => r.url.includes('/archiv?quelle=sicherung&anonym=false'))
      .flush(new Blob(['PK']));
    await ruhe();
    expect(URL.createObjectURL).toHaveBeenCalled();
  });
});
