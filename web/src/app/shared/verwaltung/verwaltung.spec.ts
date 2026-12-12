import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FormsModule } from '@angular/forms';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { afterEach, describe, expect, it } from 'vitest';
import { Aenderungen, AenderungenMelden } from './aenderungen';
import { DEAKTIVIERT_SCHLUESSEL, Deaktiviert } from './deaktiviert';
import { passt } from './listenleiste';
import { zahlHinweis } from './zahlbereich';

@Component({
  imports: [Deaktiviert],
  template: `<sw-deaktiviert [anzahl]="anzahl()" schluessel="test"><p>Inhalt</p></sw-deaktiviert>`,
})
class MitDeaktiviert {
  readonly anzahl = signal(2);
}

@Component({
  imports: [FormsModule, AenderungenMelden],
  template: `<form swAenderungen (ngSubmit)="(0)"><input name="a" [(ngModel)]="wert" /></form>`,
})
class MitFormular {
  wert = '';
}

const transloco = TranslocoTestingModule.forRoot({
  langs: { de: { allgemein: { deaktiviert: 'Deaktiviert ({{ anzahl }})' } } },
  translocoConfig: { availableLangs: ['de'], defaultLang: 'de' },
});

describe('Verwaltung einheitlich (VW-09 bis VW-12)', () => {
  afterEach(() => localStorage.removeItem(DEAKTIVIERT_SCHLUESSEL));

  it('zeigt deaktivierte Einträge zugeklappt mit Anzahl und merkt sich das Aufklappen (VW-10)', async () => {
    TestBed.configureTestingModule({ imports: [transloco] });
    const f = TestBed.createComponent(MitDeaktiviert);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const details = el.querySelector('details') as HTMLDetailsElement;
    expect(details.open).toBe(false);
    expect(el.querySelector('summary')?.textContent).toContain('Deaktiviert (2)');
    details.open = true;
    details.dispatchEvent(new Event('toggle'));
    expect(JSON.parse(localStorage.getItem(DEAKTIVIERT_SCHLUESSEL) ?? '[]')).toEqual(['test']);
    f.componentInstance.anzahl.set(0);
    await f.whenStable();
    expect(el.querySelector('details')).toBeNull();
  });

  it('sucht ohne Gross-/Kleinschreibung über mehrere Texte (VW-09)', () => {
    expect(passt('', 'Boot')).toBe(true);
    expect(passt('bo', 'Ufer', 'BOOT')).toBe(true);
    expect(passt('x', 'Boot', null)).toBe(false);
  });

  it('beschreibt Zahlenfelder mit Bereich, Einheit und Standard (VW-12)', () => {
    const t = (_k: string, p?: Record<string, unknown>) => `Standard ${String(p?.['wert'])}`;
    expect(zahlHinweis('0', '200', 'm', 50, t)).toBe('0–200 m · Standard 50');
    expect(zahlHinweis('1', '48', undefined, undefined, t)).toBe('1–48');
  });

  it('meldet geänderte Formulare, bis sie gespeichert sind (VW-11)', async () => {
    TestBed.configureTestingModule({ imports: [transloco] });
    const f = TestBed.createComponent(MitFormular);
    await f.whenStable();
    const aenderungen = TestBed.inject(Aenderungen);
    const input = (f.nativeElement as HTMLElement).querySelector('input') as HTMLInputElement;
    input.value = 'neu';
    input.dispatchEvent(new Event('input'));
    await f.whenStable();
    expect(aenderungen.offen()).toBe(true);
    (f.nativeElement as HTMLElement).querySelector('form')?.dispatchEvent(new Event('submit'));
    expect(aenderungen.offen()).toBe(false);
    input.value = 'nochmals';
    input.dispatchEvent(new Event('input'));
    expect(aenderungen.offen()).toBe(true);
    f.destroy();
    expect(aenderungen.offen()).toBe(false);
  });
});
