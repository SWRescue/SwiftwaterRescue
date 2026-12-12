import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { partnerAbfragen } from '../../core/api/generiert/fn/partnerorganisationen/partner-abfragen';
import { partnerAnlegen } from '../../core/api/generiert/fn/partnerorganisationen/partner-anlegen';
import { partnerTesten } from '../../core/api/generiert/fn/partnerorganisationen/partner-testen';
import type { FoederationVerwaltungDto, PartnerDto } from '../../core/api/generiert/models';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import {
  alsDaten,
  alsFormular,
  leeresFormular,
  PartnerVerwaltung,
  schluesselWert,
} from './partner-verwaltung';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

const transloco = TranslocoTestingModule.forRoot({
  langs: { de: {} },
  translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
});

const kontext = {
  provide: OrganisationKontext,
  useValue: { kennung: signal('demo'), darf: () => signal(true) },
};

const partner: PartnerDto = {
  id: 'p1',
  name: 'Nachbarn',
  art: 'Extern',
  adresse: 'https://nachbar.example.ch',
  kennung: 'nachbar',
  aktiv: true,
  schluesselGesetzt: true,
  alleGruppen: false,
  gruppen: ['g1'],
  typen: [{ partnerTyp: 't-p', eigenerTyp: 't1' }],
  info: {
    name: 'Nachbarn',
    version: '1.0',
    typen: [{ id: 't-p', name: 'Einsatz' }],
    gruppen: [],
    stand: '2026-12-11T10:00:00Z',
  },
  geprueft: '2026-12-11T10:00:00Z',
  fehler: null,
  ampel: 'gruen',
};

const verwaltung: FoederationVerwaltungDto = {
  eigeneAdresse: 'https://wir.example.ch',
  eigeneKennung: 'demo',
  partner: [partner],
  typen: [{ id: 't1', name: 'Einsatz' }],
  gruppen: [{ id: 'g1', name: 'Gruppe 1' }],
  taeglichTesten: true,
  letzterTest: '2026-12-11T09:00:00Z',
};

describe('Partnerorganisationen', () => {
  it('wandelt die Schlüsselwahl für die API', () => {
    const f = leeresFormular();
    expect(schluesselWert(f)).toBe('neu');
    f.schluesselwahl = 'entfernen';
    expect(schluesselWert(f)).toBe('-');
    f.schluesselwahl = 'eingeben';
    f.schluessel = ' swf1_abc ';
    expect(schluesselWert(f)).toBe('swf1_abc');
    f.schluesselwahl = 'behalten';
    expect(schluesselWert(f)).toBeNull();
    f.art = 'Intern';
    f.schluesselwahl = 'neu';
    expect(schluesselWert(f)).toBeNull();
  });

  it('übernimmt eine Vereinbarung ins Formular und zurück', () => {
    const f = alsFormular(partner);
    expect(f.schluesselwahl).toBe('behalten');
    expect(f.typen['t-p']).toBe('t1');
    f.kennung = ' Nachbar ';
    f.typen['t-x'] = '';
    const d = alsDaten(f);
    expect(d.kennung).toBe('nachbar');
    expect(d.schluessel).toBeNull();
    expect(d.typen).toEqual([{ partnerTyp: 't-p', eigenerTyp: 't1' }]);
    expect(d.gruppen).toEqual(['g1']);
    f.alleGruppen = true;
    expect(alsDaten(f).gruppen).toEqual([]);
  });

  it('zeigt die Liste, legt an und zeigt den neuen Schlüssel einmal', async () => {
    const invoke = vi.fn<(fn: unknown, params?: unknown) => Promise<unknown>>(async (fn) => {
      if (fn === partnerAbfragen) {
        return verwaltung;
      }
      if (fn === partnerAnlegen) {
        return { id: 'p2', schluessel: 'swf1_' + 'a'.repeat(48) };
      }
      if (fn === partnerTesten) {
        return { hin: true, zurueck: true, fehler: null, ms: 12, info: partner.info };
      }
      throw new Error('unerwartet');
    });
    TestBed.configureTestingModule({
      imports: [PartnerVerwaltung, transloco],
      providers: [{ provide: Api, useValue: { invoke } }, kontext],
    });
    const fixture = TestBed.createComponent(PartnerVerwaltung);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[data-test="liste"]')?.textContent).toContain('Nachbarn');
    expect(el.querySelector('[data-test="ampel"]')?.className).toContain('gruen');
    expect((el.querySelector('[data-test="taeglich"]') as HTMLInputElement).checked).toBe(true);
    expect(el.querySelector('[data-test="letzter-test"]')).not.toBeNull();
    expect(el.querySelector('[data-test="eigene"]')?.textContent).toContain(
      'https://wir.example.ch',
    );

    (el.querySelector('[data-test="testen"]') as HTMLButtonElement).click();
    await ruhe();
    fixture.detectChanges();
    expect(el.querySelector('[data-test="test"]')).not.toBeNull();

    (el.querySelector('[data-test="neu"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    await ruhe();
    expect(el.querySelector('[data-test="formular"]')).not.toBeNull();
    (el.querySelector('[data-test="speichern"]') as HTMLButtonElement).click();
    await ruhe();
    await ruhe();
    fixture.detectChanges();
    const anlegen = invoke.mock.calls.find(([fn]) => fn === partnerAnlegen);
    expect((anlegen?.[1] as { body: { schluessel: string } }).body.schluessel).toBe('neu');
    expect(el.querySelector('[data-test="neuer-schluessel"]')?.textContent).toContain('swf1_');
    expect(el.querySelector('[data-test="formular"]')).toBeNull();
  });
});
