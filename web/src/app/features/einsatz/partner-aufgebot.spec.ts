import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import type { PartnerAufgebotDto } from '../../core/api/generiert/models';
import { DemoModus } from '../../core/demo/demo-modus';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { PartnerAufgebot, PartnerWahl, partnerAuswahl } from './partner-aufgebot';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

const transloco = TranslocoTestingModule.forRoot({
  langs: { de: {} },
  translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
});

const liste: PartnerAufgebotDto[] = [
  {
    partnerId: 'p1',
    name: 'Nachbarn',
    gruppen: [{ id: 'g1', name: 'Boot', mitglieder: 4 }],
    fehler: null,
  },
  { partnerId: 'p2', name: 'Fern', gruppen: [], fehler: 'foederation.nicht_erreichbar' },
];

function erstellen(demo: boolean, antwort: PartnerAufgebotDto[]) {
  const invoke = vi.fn(async () => antwort);
  TestBed.configureTestingModule({
    imports: [PartnerAufgebot, transloco],
    providers: [
      { provide: Api, useValue: { invoke } },
      { provide: OrganisationKontext, useValue: { kennung: signal('demo') } },
      { provide: DemoModus, useValue: { aktiv: signal(demo) } },
    ],
  });
  const fixture = TestBed.createComponent(PartnerAufgebot);
  const wahl: PartnerWahl = new Map();
  fixture.componentRef.setInput('typId', 't1');
  fixture.componentRef.setInput('wahl', wahl);
  return { fixture, wahl, invoke };
}

describe('Partner aufbieten', () => {
  it('lässt Partner ohne Gruppe in der Anfrage weg', () => {
    const wahl: PartnerWahl = new Map([
      ['p1', new Set(['g1', 'g2'])],
      ['p2', new Set<string>()],
    ]);
    expect(partnerAuswahl(wahl)).toEqual([{ partnerId: 'p1', gruppen: ['g1', 'g2'] }]);
  });

  it('zeigt Gruppen und Fehler je Partner und merkt sich die Wahl', async () => {
    const { fixture, wahl } = erstellen(false, liste);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).toContain('Nachbarn');
    expect(el.textContent).toContain('fehler.foederation.nicht_erreichbar');
    const box = el.querySelector('[data-test="partner-gruppe"]') as HTMLInputElement;
    box.click();
    expect(partnerAuswahl(wahl)).toEqual([{ partnerId: 'p1', gruppen: ['g1'] }]);
    box.click();
    expect(partnerAuswahl(wahl)).toEqual([]);
  });

  it('bleibt ohne Partner und im Demo leer', async () => {
    const { fixture, invoke } = erstellen(true, liste);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    expect(invoke).not.toHaveBeenCalled();
    expect(fixture.nativeElement.querySelector('[data-test="partner-aufgebot"]')).toBeNull();
  });
});
