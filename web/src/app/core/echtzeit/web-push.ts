import { Injectable, inject, signal } from '@angular/core';
import { Api } from '../api/generiert/api';
import { pushGeraetAbmelden } from '../api/generiert/fn/push/push-geraet-abmelden';
import { pushGeraetAnmelden } from '../api/generiert/fn/push/push-geraet-anmelden';
import { pushKonfigurationAbfragen } from '../api/generiert/fn/push/push-konfiguration-abfragen';
import { PUSH_SCHLUESSEL as TOKEN_SCHLUESSEL } from '../anmeldung/sitzung.service';
import { istNativeApp } from '../pwa/pwa';

/** Stand von Web-Push auf diesem Gerät. */
export type PushStand =
  'unbekannt' | 'aus' | 'nicht_eingerichtet' | 'nicht_unterstuetzt' | 'verweigert' | 'an';

/**
 * Web-Push über Firebase Cloud Messaging (EI-03, ADR 0019). Der Server liefert die öffentliche Konfiguration;
 * ohne Firebase-Dienstkonto ist Push aus. Das Firebase-SDK wird erst beim Einschalten geladen.
 */
@Injectable({ providedIn: 'root' })
export class WebPush {
  private readonly api = inject(Api);
  readonly stand = signal<PushStand>('unbekannt');

  async pruefen(): Promise<void> {
    // In der nativen App kommen die Meldungen über die App (PW-04).
    if (istNativeApp() || !('serviceWorker' in navigator) || typeof Notification === 'undefined') {
      this.stand.set('nicht_unterstuetzt');
      return;
    }
    const konfiguration = await this.api.invoke(pushKonfigurationAbfragen).catch(() => null);
    if (!konfiguration?.aktiv) {
      this.stand.set('nicht_eingerichtet');
    } else if (Notification.permission === 'denied') {
      this.stand.set('verweigert');
    } else {
      this.stand.set(localStorage.getItem(TOKEN_SCHLUESSEL) ? 'an' : 'aus');
    }
  }

  async einschalten(): Promise<void> {
    const konfiguration = await this.api.invoke(pushKonfigurationAbfragen);
    if (!konfiguration.aktiv || !konfiguration.vapidSchluessel) {
      this.stand.set('nicht_eingerichtet');
      return;
    }
    if ((await Notification.requestPermission()) !== 'granted') {
      this.stand.set('verweigert');
      return;
    }
    const [{ initializeApp }, { getMessaging, getToken }] = await Promise.all([
      import('firebase/app'),
      import('firebase/messaging'),
    ]);
    const parameter = new URLSearchParams({ config: JSON.stringify(konfiguration.web) });
    const registrierung = await navigator.serviceWorker.register(`sw.js?${parameter.toString()}`);
    const app = initializeApp(konfiguration.web, 'swiftwater');
    const token = await getToken(getMessaging(app), {
      vapidKey: konfiguration.vapidSchluessel,
      serviceWorkerRegistration: registrierung,
    });
    await this.api.invoke(pushGeraetAnmelden, { body: { token, plattform: 'Web' } });
    localStorage.setItem(TOKEN_SCHLUESSEL, token);
    this.stand.set('an');
  }

  /** Beim Ausschalten und beim Abmelden: Das Gerät erhält keine Meldungen mehr für dieses Konto. */
  async ausschalten(): Promise<void> {
    const token = localStorage.getItem(TOKEN_SCHLUESSEL);
    localStorage.removeItem(TOKEN_SCHLUESSEL);
    if (token) {
      await this.api
        .invoke(pushGeraetAbmelden, { body: { token, plattform: 'Web' } })
        .catch(() => undefined);
    }
    if (this.stand() === 'an') {
      this.stand.set('aus');
    }
  }
}
