import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { describe, expect, it, vi } from 'vitest';
import { Api } from '../../core/api/generiert/api';
import { assistentFragen } from '../../core/api/generiert/fn/assistent/assistent-fragen';
import { assistentModiAbfragen } from '../../core/api/generiert/fn/assistent/assistent-modi-abfragen';
import { assistentVerwaltungAbfragen } from '../../core/api/generiert/fn/assistent-verwaltung/assistent-verwaltung-abfragen';
import { assistentVerwaltungSpeichern } from '../../core/api/generiert/fn/assistent-verwaltung/assistent-verwaltung-speichern';
import { assistentVerbrauchAbfragen } from '../../core/api/generiert/fn/assistent-verwaltung/assistent-verbrauch-abfragen';
import type { Assistentmodus } from '../../core/api/generiert/models';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { verlaufFuer } from './assistent';
import { AssistentFenster } from './assistent-fenster';
import { alsFreigaben, alsMatrix, AssistentVerwaltung } from './assistent-verwaltung';
import { waehlbar } from './mein-assistent';

const ruhe = () => new Promise((fertig) => setTimeout(fertig));

const transloco = TranslocoTestingModule.forRoot({
  langs: { de: {} },
  translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
});

const kontext = {
  provide: OrganisationKontext,
  useValue: { kennung: signal('demo'), darf: () => signal(true) },
};

describe('AI-Assistent', () => {
  it('wandelt Freigaben in die Matrix und zurück, ohne «Aus»', () => {
    const m = alsMatrix([{ bereich: 'adm', rolle: 'r1', funktion: 'stats', modus: 'AufAbruf' }]);
    expect(m['adm|r1|stats']).toBe('AufAbruf');
    m['t1|r2|sit'] = 'Aus';
    expect(alsFreigaben(m)).toEqual([
      { bereich: 'adm', rolle: 'r1', funktion: 'stats', modus: 'AufAbruf' },
    ]);
  });

  it('bietet nur Modi bis zur Freigabe an, freie Fragen nie begleitend', () => {
    expect(waehlbar('sit', 'AufAbruf')).toEqual(['Aus', 'AufAbruf']);
    expect(waehlbar('chat', 'Begleitend')).toEqual(['Aus', 'AufAbruf']);
    expect(waehlbar('log', 'Begleitend')).toHaveLength(3);
  });

  it('schickt höchstens zehn Wortwechsel mit', () => {
    const liste = Array.from({ length: 12 }, (_, i) => ({ frage: `f${i}`, antwort: 'a' }));
    expect(verlaufFuer(liste)).toHaveLength(10);
    expect(verlaufFuer(liste)[0].frage).toBe('f2');
  });

  async function fenster(modi: Record<string, Assistentmodus>, bereit = true) {
    const invoke = vi.fn<(fn: unknown, params?: unknown) => Promise<unknown>>(async (fn) => {
      if (fn === assistentModiAbfragen) {
        return { bereit, modi, hoechst: modi, wahl: {} };
      }
      if (fn === assistentFragen) {
        return {
          text: 'Kurz und klar.',
          felder: { f1: 'Entwurf' },
          anonymisiert: true,
          modell: 'm1',
        };
      }
      return null;
    });
    TestBed.configureTestingModule({
      imports: [AssistentFenster, transloco],
      providers: [{ provide: Api, useValue: { invoke } }, kontext],
    });
    const fixture = TestBed.createComponent(AssistentFenster);
    fixture.componentRef.setInput('funktion', 'aar');
    fixture.componentRef.setInput('einsatzId', 'e1');
    fixture.componentRef.setInput('uebernehmbar', true);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    return { fixture, invoke, el: fixture.nativeElement as HTMLElement };
  }

  it('erscheint ohne Freigabe nicht', async () => {
    const { el } = await fenster({ aar: 'Aus', chat: 'Aus' });
    expect(el.querySelector('[data-test="assistent-oeffnen"]')).toBeNull();
  });

  it('erscheint nicht, solange der Assistent nicht bereit ist', async () => {
    const { el } = await fenster({ aar: 'AufAbruf', chat: 'AufAbruf' }, false);
    expect(el.querySelector('[data-test="assistent-oeffnen"]')).toBeNull();
  });

  it('erstellt auf Abruf einen Vorschlag und übernimmt Feldentwürfe', async () => {
    const { fixture, invoke, el } = await fenster({ aar: 'AufAbruf', chat: 'Aus' });
    const uebernommen = vi.fn();
    fixture.componentInstance.uebernommen.subscribe(uebernommen);
    (el.querySelector('[data-test="assistent-oeffnen"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(el.querySelector('[data-test="assistent-frage"]')).toBeNull();
    (el.querySelector('[data-test="assistent-erstellen"]') as HTMLButtonElement).click();
    await ruhe();
    fixture.detectChanges();
    const anfrage = invoke.mock.calls.find(([fn]) => fn === assistentFragen)?.[1] as {
      body: { funktion: string; einsatzId: string; begleitend: boolean };
    };
    expect(anfrage.body).toMatchObject({ funktion: 'aar', einsatzId: 'e1', begleitend: false });
    expect(el.querySelector('[data-test="assistent-vorschlag"]')?.textContent).toContain(
      'Kurz und klar.',
    );
    (el.querySelector('[data-test="assistent-uebernehmen"]') as HTMLButtonElement).click();
    expect(uebernommen).toHaveBeenCalledWith({ f1: 'Entwurf' });
  });

  it('bereitet den Vorschlag im Modus «Begleitend» beim Öffnen vor', async () => {
    const { invoke } = await fenster({ aar: 'Begleitend', chat: 'Aus' });
    await ruhe();
    const anfrage = invoke.mock.calls.find(([fn]) => fn === assistentFragen)?.[1] as {
      body: { begleitend: boolean };
    };
    expect(anfrage.body.begleitend).toBe(true);
  });

  it('stellt freie Fragen mit Verlauf über die Ansicht', async () => {
    const { fixture, invoke, el } = await fenster({ aar: 'Aus', chat: 'AufAbruf' });
    (el.querySelector('[data-test="assistent-oeffnen"]') as HTMLButtonElement).click();
    fixture.detectChanges();
    const feld = el.querySelector('[data-test="assistent-frage"]') as HTMLTextAreaElement;
    feld.value = 'Wer leitet?';
    feld.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (el.querySelector('[data-test="assistent-fragen"]') as HTMLButtonElement).click();
    await ruhe();
    fixture.detectChanges();
    const anfrage = invoke.mock.calls.find(([fn]) => fn === assistentFragen)?.[1] as {
      body: { funktion: string; frage: string; ueber: string };
    };
    expect(anfrage.body).toMatchObject({ funktion: 'chat', frage: 'Wer leitet?', ueber: 'aar' });
    expect(el.textContent).toContain('Wer leitet?');
  });

  it('speichert in der Verwaltung Freigaben und Datenschutz, ohne den Schlüssel zu zeigen', async () => {
    const invoke = vi.fn<(fn: unknown, params?: unknown) => Promise<unknown>>(async (fn) => {
      if (fn === assistentVerwaltungAbfragen) {
        return {
          einstellungen: {
            aktiv: true,
            anbieter: 'anthropic',
            basisUrl: '',
            modell: 'claude-opus-5-5',
            schluesselGesetzt: true,
            wartezeitS: 60,
            antwortlaenge: 2000,
            proTag: 0,
            proPersonTag: 0,
            bereit: true,
          },
          freigaben: [{ bereich: 'adm', rolle: 'r1', funktion: 'stats', modus: 'AufAbruf' }],
          standard: true,
          datenschutz: [],
          rollen: [
            { id: 'r1', name: 'Systemadministration', spezialrolle: false },
            { id: 's1', name: 'Einsatzleitung', spezialrolle: true },
          ],
          typen: [{ id: 't1', name: 'Einsatz' }],
        };
      }
      if (fn === assistentVerbrauchAbfragen) {
        return { heute: 0, proTag: 0, funktionen: [], personen: [] };
      }
      return null;
    });
    TestBed.configureTestingModule({
      imports: [AssistentVerwaltung, transloco],
      providers: [{ provide: Api, useValue: { invoke } }, kontext],
    });
    const fixture = TestBed.createComponent(AssistentVerwaltung);
    fixture.detectChanges();
    await ruhe();
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect((el.querySelector('[data-test="schluessel"]') as HTMLInputElement).value).toBe('');
    expect(el.querySelector('[data-test="standard"]')).not.toBeNull();
    // In der Verwaltung keine Spezialrollen
    expect(el.querySelectorAll('[data-test="matrix"] tbody tr')).toHaveLength(1);
    (el.querySelector('[data-test="speichern"]') as HTMLButtonElement).click();
    await ruhe();
    const gespeichert = invoke.mock.calls.find(
      ([fn]) => fn === assistentVerwaltungSpeichern,
    )?.[1] as {
      body: { schluessel: string | null; freigaben: unknown[]; datenschutz: unknown[] };
    };
    expect(gespeichert.body.schluessel).toBeNull();
    expect(gespeichert.body.freigaben).toHaveLength(1);
    expect(gespeichert.body.datenschutz).toEqual([
      { einsatztypId: 't1', namenErsetzen: true, koordinatenRunden: true },
    ]);
  });
});
