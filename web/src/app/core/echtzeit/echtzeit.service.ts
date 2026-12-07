import { Injectable, effect, inject, signal } from '@angular/core';
import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { SitzungService } from '../anmeldung/sitzung.service';
import { ApiConfiguration } from '../api/generiert/api-configuration';

/** Meldung über den Echtzeitkanal (wie `MeldungDto` im Server; nicht Teil der OpenAPI-Beschreibung). */
export interface MeldungDto {
  /** alarm, nachricht, ende oder test. */
  art: string;
  /** Kennung der Organisation. */
  mandant: string;
  einsatzId: string | null;
  /** Kritisch, Hoch, Normal, Leise oder Keine. */
  stufe: string;
  titel: string;
  text: string;
  farbe: string | null;
  ton: string | null;
}

/** Hinweis «Einsatz neu laden»; die Nummer macht gleiche Einsätze nacheinander unterscheidbar. */
export interface Aenderung {
  einsatzId: string;
  nummer: number;
}

/**
 * Echtzeitkanal zur API (SignalR, ADR 0019): «einsatz» = neu laden, «meldung» = Alarm, Nachricht, Ende oder Test.
 * Ohne Verbindung fragen die Seiten regelmässig ab (`verbunden()` ist dann false).
 */
@Injectable({ providedIn: 'root' })
export class EchtzeitService {
  private readonly sitzung = inject(SitzungService);
  private readonly konfiguration = inject(ApiConfiguration);
  private verbindung: HubConnection | null = null;
  private mandant = '';
  private zaehler = 0;

  readonly verbunden = signal(false);
  readonly aenderung = signal<Aenderung | null>(null);
  readonly meldung = signal<MeldungDto | null>(null);

  constructor() {
    // Nach dem Abmelden keine Meldungen mehr für das bisherige Konto.
    effect(() => {
      if (!this.sitzung.angemeldet()) {
        void this.trennen();
      }
    });
  }

  /** Verbindet mit dem Kanal der Organisation; eine bestehende Verbindung zu einer anderen wird beendet. */
  async verbinden(mandant: string): Promise<void> {
    if (this.mandant === mandant && this.verbindung) {
      return;
    }
    await this.trennen();
    this.mandant = mandant;
    const verbindung = new HubConnectionBuilder()
      .withUrl(`${this.konfiguration.rootUrl}/api/t/${encodeURIComponent(mandant)}/echtzeit`, {
        accessTokenFactory: async () => (await this.sitzung.zugriffstoken()) ?? '',
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000, 60000])
      .configureLogging(LogLevel.None)
      .build();
    verbindung.on('einsatz', (einsatzId: string) =>
      this.aenderung.set({ einsatzId, nummer: ++this.zaehler }),
    );
    verbindung.on('meldung', (meldung: MeldungDto) => this.meldung.set(meldung));
    verbindung.onreconnecting(() => this.verbunden.set(false));
    verbindung.onreconnected(() => this.verbunden.set(true));
    verbindung.onclose(() => this.verbunden.set(false));
    this.verbindung = verbindung;
    try {
      await verbindung.start();
      this.verbunden.set(verbindung.state === HubConnectionState.Connected);
    } catch {
      // Kein Echtzeitkanal (z. B. Proxy ohne WebSockets): Die Seiten fragen regelmässig ab.
      this.verbunden.set(false);
    }
  }

  async trennen(): Promise<void> {
    const alt = this.verbindung;
    this.verbindung = null;
    this.mandant = '';
    this.verbunden.set(false);
    if (alt) {
      await alt.stop().catch(() => undefined);
    }
  }
}
