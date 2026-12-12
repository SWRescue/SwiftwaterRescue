import { HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { tap } from 'rxjs';
import { LaufzeitKonfiguration } from '../konfiguration/laufzeit-konfiguration';

/** Die native App (Flutter) meldet sich in ihrer WebView mit diesem Teil der Browserkennung (PW-04). */
const NATIVE_KENNUNG = /SwiftwaterRescueApp\//;

/** Zeit der letzten Verbindung, die der Service Worker einer Antwort aus dem Zwischenspeicher mitgibt. */
export const OFFLINE_KOPF = 'X-Sw-Offline';

export function istNativeApp(kennung = globalThis.navigator?.userAgent ?? ''): boolean {
  return NATIVE_KENNUNG.test(kennung);
}

/** Manifest und Symbol des Home-Bildschirms je System (RB-11: Test orange, Entwicklung grün umrandet). */
export function systemSymboleSetzen(
  system: LaufzeitKonfiguration['system'],
  dokument: Document,
): void {
  if (system === 'prod') {
    return;
  }
  dokument
    .querySelector('link[rel="manifest"]')
    ?.setAttribute('href', `manifest-${system}.webmanifest`);
  dokument
    .querySelector('link[rel="apple-touch-icon"]')
    ?.setAttribute('href', `img/${system}/apple-touch-icon.png`);
}

/** Die von Chrome und Edge angebotene Installation (nicht in allen Typdefinitionen enthalten). */
interface InstallAufforderung extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' }>;
}

/**
 * Installierbare Web-App (PW-01 bis PW-05): registriert den Service Worker, bietet «App installieren» an und
 * merkt sich, ob die angezeigten Daten aus dem Zwischenspeicher stammen. Kehrt die Verbindung zurück, lädt die
 * App neu. In der nativen App gibt es weder Service Worker noch Web-Push noch Installation.
 */
@Injectable({ providedIn: 'root' })
export class Pwa {
  readonly nativ = istNativeApp();
  /** Zeit der letzten Verbindung, solange Antworten aus dem Zwischenspeicher kommen. */
  readonly offlineSeit = signal<Date | null>(null);
  readonly online = signal(globalThis.navigator?.onLine ?? true);
  readonly installierbar = signal(false);
  private aufforderung: InstallAufforderung | null = null;

  async starten(): Promise<void> {
    globalThis.addEventListener?.('offline', () => this.online.set(false));
    globalThis.addEventListener?.('online', () => {
      this.online.set(true);
      if (this.offlineSeit()) {
        globalThis.location.reload();
      }
    });
    if (this.nativ) {
      return;
    }
    globalThis.addEventListener?.('beforeinstallprompt', (ereignis) => {
      ereignis.preventDefault();
      this.aufforderung = ereignis as InstallAufforderung;
      this.installierbar.set(true);
    });
    globalThis.addEventListener?.('appinstalled', () => this.installierbar.set(false));
    if (!('serviceWorker' in navigator)) {
      return;
    }
    // Eine Registrierung mit Push-Konfiguration bleibt bestehen (sonst gingen die Meldungen verloren).
    const bisher = await navigator.serviceWorker.getRegistration().catch(() => undefined);
    const skript = bisher?.active?.scriptURL ?? '';
    const parameter = skript.includes('config=') ? new URL(skript).search : '';
    await navigator.serviceWorker.register(`sw.js${parameter}`).catch(() => undefined);
  }

  async installieren(): Promise<void> {
    const aufforderung = this.aufforderung;
    if (!aufforderung) {
      return;
    }
    await aufforderung.prompt();
    if ((await aufforderung.userChoice).outcome === 'accepted') {
      this.aufforderung = null;
      this.installierbar.set(false);
    }
  }

  /** Vom Interceptor: Antwort aus dem Zwischenspeicher (Zeit) oder frisch vom Server (null). */
  antwort(offline: string | null): void {
    if (offline === null) {
      if (this.offlineSeit()) {
        this.offlineSeit.set(null);
      }
      return;
    }
    const zeit = new Date(offline);
    if (!this.offlineSeit() || Number.isNaN(zeit.getTime()) || zeit < this.offlineSeit()!) {
      this.offlineSeit.set(Number.isNaN(zeit.getTime()) ? new Date(0) : zeit);
    }
  }
}

/** Erkennt Antworten aus dem Zwischenspeicher des Service Workers (PW-04). */
export const offlineInterceptor: HttpInterceptorFn = (anfrage, weiter) => {
  const pwa = inject(Pwa);
  return weiter(anfrage).pipe(
    tap((ereignis) => {
      if (ereignis instanceof HttpResponse) {
        pwa.antwort(ereignis.headers.get(OFFLINE_KOPF));
      }
    }),
  );
};
