import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { FarbschemaService, sonneOben } from './farbschema.service';

describe('FarbschemaService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.removeAttribute('data-glove');
    TestBed.resetTestingModule();
  });

  it('folgt ohne Wahl dem Gerät', () => {
    TestBed.inject(FarbschemaService);
    expect(document.documentElement.hasAttribute('data-theme')).toBe(false);
  });

  it('schaltet um und merkt sich die Wahl im Browser', () => {
    const farbschema = TestBed.inject(FarbschemaService);
    farbschema.waehlen('dunkel');
    farbschema.umschalten();
    expect(farbschema.wahl()).toBe('hell');
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    expect(localStorage.getItem('sw.farbschema')).toBe('hell');
    expect(document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')?.content).toBe(
      '#eef3f6',
    );
    farbschema.waehlen('auto');
    expect(localStorage.getItem('sw.farbschema')).toBeNull();
  });

  it('zeigt den Nachtmodus rot und merkt Handschuh und Wachhalten (FS-06 bis FS-08)', () => {
    const farbschema = TestBed.inject(FarbschemaService);
    farbschema.waehlen('nacht');
    expect(document.documentElement.getAttribute('data-theme')).toBe('night');
    expect(farbschema.hell()).toBe(false);
    farbschema.handschuhSetzen(true);
    expect(document.documentElement.hasAttribute('data-glove')).toBe(true);
    expect(localStorage.getItem('sw.handschuh')).toBe('1');
    farbschema.wachHaltenSetzen(true);
    expect(localStorage.getItem('sw.wachhalten')).toBe('1');
  });

  it('kennt Tag und Nacht am Einsatzort', () => {
    // Zürich: 21. Juni 12:00 UTC Tag, 21. Dezember 22:00 UTC Nacht
    expect(sonneOben(47.37, 8.54, Date.UTC(2026, 5, 21, 12))).toBe(true);
    expect(sonneOben(47.37, 8.54, Date.UTC(2026, 11, 21, 22))).toBe(false);
  });
});
