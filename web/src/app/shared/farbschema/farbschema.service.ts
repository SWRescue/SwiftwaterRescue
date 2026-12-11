import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';

/**
 * Farbschema je Gerät und Browser (FS-02); wird nicht auf dem Server gespeichert. «nacht» ist das rote Schema für
 * die Nachtsicht, «nachtauto» tagsüber wie das Gerät und nach Sonnenuntergang rot (FS-06).
 */
export type Farbschema = 'auto' | 'dunkel' | 'hell' | 'nacht' | 'nachtauto';

const SCHLUESSEL = 'sw.farbschema';
const HANDSCHUH = 'sw.handschuh';
const WACH = 'sw.wachhalten';
const SONNE = 'sw.sonnenort';
const WAHLEN: readonly Farbschema[] = ['auto', 'dunkel', 'hell', 'nacht', 'nachtauto'];
const LEISTE = { dunkel: '#0f2430', hell: '#eef3f6', nacht: '#000000' } as const;
/** Ohne Einsatz und ohne eigenen Standort: Mitte der Schweiz. */
const SCHWEIZ: readonly [number, number] = [46.8, 8.2];

/**
 * Ob die Sonne über dem Horizont steht (vereinfachte Formel der NOAA, auf wenige Minuten genau, mit Refraktion).
 */
export function sonneOben(lat: number, lon: number, zeit: number): boolean {
  const r = Math.PI / 180;
  const n = zeit / 864e5 - 10957.5;
  const l = 280.46 + 0.9856474 * n;
  const g = (357.528 + 0.9856003 * n) * r;
  const lam = (l + 1.915 * Math.sin(g) + 0.02 * Math.sin(2 * g)) * r;
  const eps = (23.439 - 4e-7 * n) * r;
  const ra = Math.atan2(Math.cos(eps) * Math.sin(lam), Math.cos(lam));
  const dec = Math.asin(Math.sin(eps) * Math.sin(lam));
  const ha = (280.46061837 + 360.98564736629 * n + lon) * r - ra;
  const hoehe =
    Math.asin(
      Math.sin(lat * r) * Math.sin(dec) + Math.cos(lat * r) * Math.cos(dec) * Math.cos(ha),
    ) / r;
  return hoehe > -0.833;
}

/**
 * Setzt das Farbschema über <html data-theme> (light, dark, night) und die Farbe der Browser-Leiste. «Automatisch»
 * folgt der Einstellung des Geräts auch während der Anzeige (FS-03). Dazu der Handschuhmodus (<html data-glove>,
 * FS-07) und die Wahl «Bildschirm wach halten» (FS-08); alles nur je Gerät.
 */
@Injectable({ providedIn: 'root' })
export class FarbschemaService {
  private readonly dokument = inject(DOCUMENT);
  private readonly geraet = globalThis.matchMedia?.('(prefers-color-scheme: light)');
  private readonly geraetHell = signal(this.geraet?.matches ?? false);
  private readonly jetzt = signal(Date.now());

  readonly wahl = signal<Farbschema>(gespeichert());
  readonly handschuh = signal(globalThis.localStorage?.getItem(HANDSCHUH) === '1');
  readonly wachHalten = signal(globalThis.localStorage?.getItem(WACH) === '1');
  /** Ort für den Sonnenuntergang: Einsatzort, sonst eigener Standort (FS-06). */
  readonly sonnenort = signal<readonly [number, number]>(gespeicherterOrt());

  /** Rotes Schema gerade aktiv. */
  readonly nacht = computed(
    () =>
      this.wahl() === 'nacht' ||
      (this.wahl() === 'nachtauto' &&
        !sonneOben(this.sonnenort()[0], this.sonnenort()[1], this.jetzt())),
  );

  /** Tatsächlich angezeigtes Schema hell (sonst dunkel oder rot). */
  readonly hell = computed(() => {
    if (this.nacht()) {
      return false;
    }
    const w = this.wahl();
    return w === 'auto' || w === 'nachtauto' ? this.geraetHell() : w === 'hell';
  });

  constructor() {
    this.geraet?.addEventListener?.('change', (e) => {
      this.geraetHell.set(e.matches);
      this.anwenden();
    });
    // «Nachts automatisch rot»: jede Minute prüfen, ob die Sonne untergegangen ist.
    setInterval(() => {
      if (this.wahl() === 'nachtauto') {
        this.jetzt.set(Date.now());
        this.anwenden();
      }
    }, 60_000);
    this.anwenden();
  }

  waehlen(schema: Farbschema): void {
    this.wahl.set(schema);
    if (schema === 'auto') {
      globalThis.localStorage?.removeItem(SCHLUESSEL);
    } else {
      globalThis.localStorage?.setItem(SCHLUESSEL, schema);
    }
    this.jetzt.set(Date.now());
    this.anwenden();
  }

  /** Knopf ☀️/🌙: ohne Umweg zwischen hell und dunkel wechseln. */
  umschalten(): void {
    this.waehlen(this.hell() ? 'dunkel' : 'hell');
  }

  handschuhSetzen(an: boolean): void {
    this.handschuh.set(an);
    merken(HANDSCHUH, an);
    this.anwenden();
  }

  wachHaltenSetzen(an: boolean): void {
    this.wachHalten.set(an);
    merken(WACH, an);
  }

  /** Die Einsatz-App meldet den Einsatzort bzw. den eigenen Standort (FS-06). */
  ortSetzen(lat: number, lon: number): void {
    const ort = [Math.round(lat * 100) / 100, Math.round(lon * 100) / 100] as const;
    const [a, b] = this.sonnenort();
    if (a === ort[0] && b === ort[1]) {
      return;
    }
    this.sonnenort.set(ort);
    globalThis.localStorage?.setItem(SONNE, `${ort[0]},${ort[1]}`);
    this.anwenden();
  }

  private anwenden(): void {
    const html = this.dokument.documentElement;
    const wahl = this.wahl();
    if (this.nacht()) {
      html.setAttribute('data-theme', 'night');
    } else if (wahl === 'auto' || wahl === 'nachtauto') {
      html.removeAttribute('data-theme');
    } else {
      html.setAttribute('data-theme', wahl === 'hell' ? 'light' : 'dark');
    }
    if (this.handschuh()) {
      html.setAttribute('data-glove', '');
    } else {
      html.removeAttribute('data-glove');
    }
    let meta = this.dokument.querySelector<HTMLMetaElement>('meta[name="theme-color"]');
    if (!meta) {
      meta = this.dokument.createElement('meta');
      meta.name = 'theme-color';
      this.dokument.head.appendChild(meta);
    }
    meta.content = this.nacht() ? LEISTE.nacht : this.hell() ? LEISTE.hell : LEISTE.dunkel;
  }
}

function merken(schluessel: string, an: boolean): void {
  if (an) {
    globalThis.localStorage?.setItem(schluessel, '1');
  } else {
    globalThis.localStorage?.removeItem(schluessel);
  }
}

function gespeichert(): Farbschema {
  const wert = globalThis.localStorage?.getItem(SCHLUESSEL) as Farbschema | null;
  return wert && WAHLEN.includes(wert) && wert !== 'auto' ? wert : 'auto';
}

function gespeicherterOrt(): readonly [number, number] {
  const m = /^(-?[\d.]+),(-?[\d.]+)$/.exec(globalThis.localStorage?.getItem(SONNE) ?? '');
  return m ? [Number(m[1]), Number(m[2])] : SCHWEIZ;
}
