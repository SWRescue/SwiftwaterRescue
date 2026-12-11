import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { FarbschemaService } from './farbschema.service';

describe('FarbschemaService', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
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
});
