import { DOCUMENT } from '@angular/common';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { SysteminfoDto } from '../api/generiert/models/systeminfo-dto';
import { SysteminfoService } from './systeminfo.service';

/** Ein Eintrag aus «Was ist neu» (`aenderungen.json`, geschrieben vom Workflow «Release»). */
export interface Aenderung {
  version: string;
  datum: string;
  punkte: string[];
}

const GESEHEN = 'sw.version.gesehen';
const PRUEFEN_MS = 5 * 60_000;

/** Vergleicht zwei Versionen MAJOR.MINOR.PATCH; negativ, wenn a älter ist. */
export function versionVergleichen(a: string, b: string): number {
  const teile = (v: string) => v.split('.').map((x) => Number.parseInt(x, 10) || 0);
  const [x, y] = [teile(a), teile(b)];
  for (let i = 0; i < 3; i++) {
    if ((x[i] ?? 0) !== (y[i] ?? 0)) {
      return (x[i] ?? 0) - (y[i] ?? 0);
    }
  }
  return 0;
}

/**
 * Version der Anwendung (VS-04), Hinweis auf eine neuere Fassung (VS-06) und «Was ist neu» (VS-05).
 * Die Kennung der Auslieferung beim Laden der Seite wird alle fünf Minuten und beim Zurückkehren auf die Seite
 * mit der des Servers verglichen.
 */
@Injectable({ providedIn: 'root' })
export class VersionService {
  private readonly systeminfo = inject(SysteminfoService);
  private readonly dokument = inject(DOCUMENT);
  private geladen: string | null = null;
  private gestartet = false;

  readonly info = signal<SysteminfoDto | null>(null);
  readonly neuVerfuegbar = signal(false);
  readonly aenderungen = signal<Aenderung[]>([]);
  /** Einträge seit der zuletzt gesehenen Version; nicht leer = Fenster «Was ist neu» zeigen. */
  readonly ungesehen = signal<Aenderung[]>([]);
  readonly version = computed(() => this.info()?.version ?? null);

  /** Einmal beim Start der Anwendung; die erste Prüfung löst der Aufrufer aus (z. B. bei jeder An- und Abmeldung). */
  starten(destroy: DestroyRef): void {
    if (this.gestartet) {
      return;
    }
    this.gestartet = true;
    const timer = setInterval(() => void this.pruefen(), PRUEFEN_MS);
    const sichtbar = () => {
      if (this.dokument.visibilityState === 'visible') {
        void this.pruefen();
      }
    };
    this.dokument.addEventListener('visibilitychange', sichtbar);
    destroy.onDestroy(() => {
      clearInterval(timer);
      this.dokument.removeEventListener('visibilitychange', sichtbar);
    });
  }

  /** Lädt die Systeminfo neu (z. B. nach der Anmeldung, damit der Stand erscheint). */
  async pruefen(): Promise<void> {
    let info: SysteminfoDto;
    try {
      info = await this.systeminfo.abfragen();
    } catch {
      return;
    }
    this.info.set(info);
    if (this.geladen === null) {
      this.geladen = info.kennung;
      await this.neuigkeitenPruefen(info.version);
    } else if (info.kennung !== this.geladen) {
      this.neuVerfuegbar.set(true);
    }
  }

  neuLaden(): void {
    this.dokument.location.reload();
  }

  /** «Was ist neu» jederzeit öffnen (Profil, Verwaltung). */
  async alleZeigen(): Promise<void> {
    const liste = await this.laden();
    this.ungesehen.set(liste.slice(0, 5));
  }

  gesehen(): void {
    const v = this.version();
    if (v) {
      globalThis.localStorage?.setItem(GESEHEN, v);
    }
    this.ungesehen.set([]);
  }

  private async neuigkeitenPruefen(version: string): Promise<void> {
    const gesehen = globalThis.localStorage?.getItem(GESEHEN);
    if (!gesehen) {
      // Erster Besuch: nichts zeigen, nur merken.
      globalThis.localStorage?.setItem(GESEHEN, version);
      return;
    }
    if (versionVergleichen(gesehen, version) >= 0) {
      return;
    }
    const liste = await this.laden();
    const neu = liste.filter(
      (a) =>
        versionVergleichen(a.version, gesehen) > 0 && versionVergleichen(a.version, version) <= 0,
    );
    if (neu.length) {
      this.ungesehen.set(neu);
    } else {
      globalThis.localStorage?.setItem(GESEHEN, version);
    }
  }

  private async laden(): Promise<Aenderung[]> {
    if (this.aenderungen().length) {
      return this.aenderungen();
    }
    try {
      const antwort = await fetch('aenderungen.json', { cache: 'no-cache' });
      const liste = antwort.ok ? ((await antwort.json()) as Aenderung[]) : [];
      this.aenderungen.set(Array.isArray(liste) ? liste : []);
    } catch {
      this.aenderungen.set([]);
    }
    return this.aenderungen();
  }
}
