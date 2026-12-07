import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { Karte } from './karte';

@Component({
  imports: [Karte],
  template: '<sw-karte titel="Organisationen"><p>Inhalt</p></sw-karte><sw-karte>Ohne</sw-karte>',
})
class Gastgeber {}

describe('Karte', () => {
  it('zeigt den Titel als Überschrift und benennt den Abschnitt danach', async () => {
    const fixture = TestBed.createComponent(Gastgeber);
    await fixture.whenStable();
    const [mit, ohne] = (fixture.nativeElement as HTMLElement).querySelectorAll('sw-karte');
    expect(mit.querySelector('h2')?.textContent).toBe('Organisationen');
    expect(mit.getAttribute('aria-label')).toBe('Organisationen');
    expect(mit.querySelector('p')?.textContent).toBe('Inhalt');
    expect(ohne.querySelector('h2')).toBeNull();
    expect(ohne.hasAttribute('aria-label')).toBe(false);
  });
});
