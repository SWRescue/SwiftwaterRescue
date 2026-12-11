import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';

/** Farbschema je Gerät und Browser (FS-02); wird nicht auf dem Server gespeichert. */
export type Farbschema = 'auto' | 'dunkel' | 'hell';

const SCHLUESSEL = 'sw.farbschema';
const LEISTE = { dunkel: '#0f2430', hell: '#eef3f6' } as const;

/**
 * Setzt das Farbschema über <html data-theme> und die Farbe der Browser-Leiste. «Automatisch» folgt der
 * Einstellung des Geräts auch während der Anzeige (FS-03).
 */
@Injectable({ providedIn: 'root' })
export class FarbschemaService {
  private readonly dokument = inject(DOCUMENT);
  private readonly geraet = globalThis.matchMedia?.('(prefers-color-scheme: light)');
  private readonly geraetHell = signal(this.geraet?.matches ?? false);

  readonly wahl = signal<Farbschema>(gespeichert());
  /** Tatsächlich angezeigtes Schema. */
  readonly hell = computed(() =>
    this.wahl() === 'auto' ? this.geraetHell() : this.wahl() === 'hell',
  );

  constructor() {
    this.geraet?.addEventListener?.('change', (e) => {
      this.geraetHell.set(e.matches);
      this.anwenden();
    });
    this.anwenden();
  }

  waehlen(schema: Farbschema): void {
    this.wahl.set(schema);
    if (schema === 'auto') {
      globalThis.localStorage?.removeItem(SCHLUESSEL);
    } else {
      globalThis.localStorage?.setItem(SCHLUESSEL, schema);
    }
    this.anwenden();
  }

  /** Knopf ☀️/🌙: ohne Umweg zwischen hell und dunkel wechseln. */
  umschalten(): void {
    this.waehlen(this.hell() ? 'dunkel' : 'hell');
  }

  private anwenden(): void {
    const html = this.dokument.documentElement;
    const wahl = this.wahl();
    if (wahl === 'auto') {
      html.removeAttribute('data-theme');
    } else {
      html.setAttribute('data-theme', wahl === 'hell' ? 'light' : 'dark');
    }
    let meta = this.dokument.querySelector<HTMLMetaElement>('meta[name="theme-color"]');
    if (!meta) {
      meta = this.dokument.createElement('meta');
      meta.name = 'theme-color';
      this.dokument.head.appendChild(meta);
    }
    meta.content = this.hell() ? LEISTE.hell : LEISTE.dunkel;
  }
}

function gespeichert(): Farbschema {
  const wert = globalThis.localStorage?.getItem(SCHLUESSEL);
  return wert === 'hell' || wert === 'dunkel' ? wert : 'auto';
}
