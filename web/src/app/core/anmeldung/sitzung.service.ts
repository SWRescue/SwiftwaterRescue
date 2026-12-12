import { HttpContext, HttpContextToken } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { Api } from '../api/generiert/api';
import { abmelden } from '../api/generiert/fn/konto/abmelden';
import { pushGeraetAbmelden } from '../api/generiert/fn/push/push-geraet-abmelden';
import { anmelden } from '../api/generiert/fn/konto/anmelden';
import { erneuern } from '../api/generiert/fn/konto/erneuern';
import { ichAbfragen } from '../api/generiert/fn/konto/ich-abfragen';
import { zweiFaktorAnmelden } from '../api/generiert/fn/konto/zwei-faktor-anmelden';
import { IchDto } from '../api/generiert/models/ich-dto';
import { TokenDto } from '../api/generiert/models/token-dto';
import { istSprache, speichereSprache } from '../i18n/sprachen';

/** Anfragen mit diesem Merkmal laufen ohne Zugriffstoken und ohne Erneuerung (Anmeldung, Erneuerung selbst). */
export const OHNE_TOKEN = new HttpContextToken<boolean>(() => false);

const ERNEUERUNG_SCHLUESSEL = 'sw.erneuerungstoken';
const SPERRE = 'sw.sitzung-erneuern';
/** Push-Token dieses Browsers (siehe WebPush). */
export const PUSH_SCHLUESSEL = 'sw.push';

/** So lange vor Ablauf wird das Zugriffstoken schon erneuert. */
const VORLAUF_MS = 30_000;

export type AnmeldeErgebnis = { art: 'angemeldet' } | { art: 'zweiFaktor'; vorgang: string };

interface Zugriff {
  token: string;
  gueltigBis: number;
}

/**
 * Sitzung im Browser (ADR 0016): Das Zugriffstoken (15 min) liegt nur im Speicher, das Erneuerungstoken im
 * localStorage, damit die Anmeldung einen Neustart des Browsers übersteht. Erneuert wird unter einer
 * Sperre über alle Tabs (Web Locks), weil jedes Erneuerungstoken nur einmal gilt.
 */
@Injectable({ providedIn: 'root' })
export class SitzungService {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly zugriff = signal<Zugriff | null>(null);
  private laufendeErneuerung: Promise<boolean> | null = null;

  /** Angemeldetes Konto; null = nicht angemeldet. */
  readonly ich = signal<IchDto | null>(null);
  readonly angemeldet = computed(() => this.ich() !== null);
  /** Wird gesetzt, sobald der Start (Erneuerung aus dem Speicher) abgeschlossen ist. */
  readonly bereit = signal(false);

  /** Beim Start der Anwendung: gespeicherte Sitzung wieder aufnehmen. */
  async starten(): Promise<void> {
    try {
      if (lesen() && (await this.erneuern())) {
        await this.ichLaden();
      }
    } finally {
      this.bereit.set(true);
    }
  }

  async anmelden(anmeldename: string, passwort: string): Promise<AnmeldeErgebnis> {
    const antwort = await this.api.invoke(
      anmelden,
      {
        body: { anmeldename, passwort, geraeteart: 'Browser', geraet: geraet(), appVersion: null },
      },
      ohneToken(),
    );
    if (antwort.token) {
      await this.uebernehmen(antwort.token);
      return { art: 'angemeldet' };
    }
    return { art: 'zweiFaktor', vorgang: antwort.zweiFaktorVorgang ?? '' };
  }

  async zweiFaktor(vorgang: string, code: string): Promise<void> {
    const token = await this.api.invoke(
      zweiFaktorAnmelden,
      { body: { vorgang, code } },
      ohneToken(),
    );
    await this.uebernehmen(token);
  }

  async abmelden(): Promise<void> {
    try {
      // Push auf diesem Gerät abmelden, sonst kämen die Alarme dieses Kontos weiter (ADR 0019).
      const push = globalThis.localStorage?.getItem(PUSH_SCHLUESSEL);
      globalThis.localStorage?.removeItem(PUSH_SCHLUESSEL);
      if (push && this.zugriff()) {
        await this.api
          .invoke(pushGeraetAbmelden, { body: { token: push, plattform: 'Web' } })
          .catch(() => undefined);
      }
      if (this.zugriff()) {
        await this.api.invoke(abmelden);
      }
    } catch {
      // Abgelaufene Sitzung: lokal trotzdem abmelden.
    } finally {
      this.beenden();
    }
  }

  /** Verwirft die Sitzung lokal (z. B. wenn der Server sie nicht mehr kennt). */
  beenden(): void {
    // Zwischengespeicherte Antworten der API gehören der abgemeldeten Person (PW-04).
    globalThis.navigator?.serviceWorker?.controller?.postMessage('abmelden');
    globalThis.localStorage?.removeItem(ERNEUERUNG_SCHLUESSEL);
    this.zugriff.set(null);
    this.ich.set(null);
  }

  async ichLaden(): Promise<IchDto> {
    const ich = await this.api.invoke(ichAbfragen);
    this.ich.set(ich);
    // Die Sprache des Kontos gilt auf allen Geräten (ML-02); ohne Wahl bleibt die des Browsers.
    if (istSprache(ich.sprache) && ich.sprache !== this.transloco.getActiveLang()) {
      this.transloco.setActiveLang(ich.sprache);
      speichereSprache(ich.sprache);
    }
    return ich;
  }

  /** Gültiges Zugriffstoken; erneuert vorher, wenn es bald abläuft. null = nicht angemeldet. */
  async zugriffstoken(): Promise<string | null> {
    const aktuell = this.zugriff();
    if (aktuell && aktuell.gueltigBis - Date.now() > VORLAUF_MS) {
      return aktuell.token;
    }
    if (!lesen()) {
      return null;
    }
    return (await this.erneuern()) ? (this.zugriff()?.token ?? null) : null;
  }

  /** Holt mit dem Erneuerungstoken ein neues Tokenpaar; false = Sitzung ist zu Ende. */
  erneuern(): Promise<boolean> {
    this.laufendeErneuerung ??= this.mitSperre(() => this.erneuernUngesperrt()).finally(
      () => (this.laufendeErneuerung = null),
    );
    return this.laufendeErneuerung;
  }

  private async erneuernUngesperrt(): Promise<boolean> {
    // Erst unter der Sperre lesen: Ein anderer Tab hat das Token vielleicht eben ersetzt.
    const erneuerungstoken = lesen();
    if (!erneuerungstoken) {
      this.beenden();
      return false;
    }
    try {
      const token = await this.api.invoke(erneuern, { body: { erneuerungstoken } }, ohneToken());
      this.speichern(token);
      return true;
    } catch {
      this.beenden();
      return false;
    }
  }

  private async uebernehmen(token: TokenDto): Promise<void> {
    this.speichern(token);
    await this.ichLaden();
  }

  private speichern(token: TokenDto): void {
    globalThis.localStorage?.setItem(ERNEUERUNG_SCHLUESSEL, token.erneuerungstoken);
    this.zugriff.set({
      token: token.zugriffstoken,
      gueltigBis: Date.parse(token.zugriffstokenGueltigBis),
    });
  }

  private mitSperre<T>(aufgabe: () => Promise<T>): Promise<T> {
    const sperren = globalThis.navigator?.locks;
    return sperren ? sperren.request(SPERRE, aufgabe) : aufgabe();
  }
}

function lesen(): string | null {
  return globalThis.localStorage?.getItem(ERNEUERUNG_SCHLUESSEL) ?? null;
}

function ohneToken(): HttpContext {
  return new HttpContext().set(OHNE_TOKEN, true);
}

/** Kurze Gerätebezeichnung für die Liste der Sitzungen. */
function geraet(): string | null {
  const agent = globalThis.navigator?.userAgent ?? '';
  const browser = /Edg\//.test(agent)
    ? 'Edge'
    : /Firefox\//.test(agent)
      ? 'Firefox'
      : /Chrome\//.test(agent)
        ? 'Chrome'
        : /Safari\//.test(agent)
          ? 'Safari'
          : null;
  return browser;
}
