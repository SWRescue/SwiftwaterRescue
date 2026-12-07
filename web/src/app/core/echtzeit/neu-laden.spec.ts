import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it, vi } from 'vitest';
import { Aenderung, EchtzeitService } from './echtzeit.service';
import { neuLaden } from './neu-laden';

describe('neuLaden', () => {
  function erzeugen(einsatzId?: string) {
    const laden = vi.fn();
    const echtzeit = { aenderung: signal<Aenderung | null>(null), verbunden: signal(true) };
    @Component({ template: '' })
    class Seite {
      constructor() {
        neuLaden(laden, einsatzId ? () => einsatzId : undefined);
      }
    }
    TestBed.configureTestingModule({
      providers: [{ provide: EchtzeitService, useValue: echtzeit }],
    });
    const fixture = TestBed.createComponent(Seite);
    TestBed.tick();
    return { fixture, laden, echtzeit };
  }

  it('lädt bei jeder Änderung neu, wenn kein Einsatz gewählt ist', () => {
    const { laden, echtzeit } = erzeugen();
    echtzeit.aenderung.set({ einsatzId: 'a', nummer: 1 });
    TestBed.tick();
    echtzeit.aenderung.set({ einsatzId: 'b', nummer: 2 });
    TestBed.tick();
    expect(laden).toHaveBeenCalledTimes(2);
  });

  it('lädt nur bei Änderungen am eigenen Einsatz neu', () => {
    const { laden, echtzeit } = erzeugen('a');
    echtzeit.aenderung.set({ einsatzId: 'b', nummer: 1 });
    TestBed.tick();
    expect(laden).not.toHaveBeenCalled();
    echtzeit.aenderung.set({ einsatzId: 'a', nummer: 2 });
    TestBed.tick();
    expect(laden).toHaveBeenCalledTimes(1);
  });

  it('fragt ohne Echtzeitverbindung regelmässig ab', () => {
    vi.useFakeTimers();
    try {
      const { laden, echtzeit, fixture } = erzeugen();
      vi.advanceTimersByTime(16_000);
      expect(laden).not.toHaveBeenCalled();
      echtzeit.verbunden.set(false);
      vi.advanceTimersByTime(16_000);
      expect(laden).toHaveBeenCalledTimes(1);
      fixture.destroy();
      vi.advanceTimersByTime(30_000);
      expect(laden).toHaveBeenCalledTimes(1);
    } finally {
      vi.useRealTimers();
    }
  });
});
