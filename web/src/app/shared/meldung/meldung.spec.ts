import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { Meldung, MeldungArt } from './meldung';

@Component({
  imports: [Meldung],
  template: '<sw-meldung [art]="art()">Text</sw-meldung>',
})
class Gastgeber {
  readonly art = signal<MeldungArt>('fehler');
}

describe('Meldung', () => {
  it('liest Fehler sofort vor, Erfolg als Status', async () => {
    const fixture = TestBed.createComponent(Gastgeber);
    await fixture.whenStable();
    const meldung = (fixture.nativeElement as HTMLElement).querySelector('sw-meldung')!;
    expect(meldung.getAttribute('role')).toBe('alert');
    expect(meldung.classList).toContain('fehler');

    fixture.componentInstance.art.set('erfolg');
    await fixture.whenStable();
    expect(meldung.getAttribute('role')).toBe('status');
    expect(meldung.classList).toContain('erfolg');
    expect(meldung.textContent).toBe('Text');
  });
});
