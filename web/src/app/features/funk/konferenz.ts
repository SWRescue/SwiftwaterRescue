import { signal } from '@angular/core';
import type { Room } from 'livekit-client';
import { KonferenzDto } from '../../core/api/generiert/models/konferenz-dto';

/** Teilnehmende der Konferenz, wie LiveKit sie meldet. */
export interface Konferenzteilnahme {
  identitaet: string;
  name: string;
  spricht: boolean;
}

/** Kurzer, leiser Ton beim Beitreten (hoch) und Verlassen (tief) der Konferenz (FK-15). */
export function ton(beitritt: boolean): void {
  try {
    const ctx = new AudioContext();
    const osc = ctx.createOscillator();
    const lautstaerke = ctx.createGain();
    osc.frequency.value = beitritt ? 880 : 440;
    lautstaerke.gain.setValueAtTime(0.06, ctx.currentTime);
    lautstaerke.gain.exponentialRampToValueAtTime(0.0001, ctx.currentTime + 0.18);
    osc.connect(lautstaerke).connect(ctx.destination);
    osc.start();
    osc.stop(ctx.currentTime + 0.2);
    osc.onended = () => void ctx.close();
  } catch {
    // Ohne Web Audio kein Ton.
  }
}

/**
 * Live-Konferenz eines Kanals über LiveKit (FK-12 bis FK-15). Die Bibliothek wird erst beim Beitritt geladen.
 * Gesprochen wird nur, solange die Sprechtaste gedrückt ist (Push-to-talk); Audio der anderen spielt automatisch.
 */
export class Konferenz {
  private raum: Room | null = null;
  private readonly elemente: HTMLMediaElement[] = [];
  readonly verbunden = signal(false);
  readonly sendet = signal(false);
  readonly teilnehmende = signal<Konferenzteilnahme[]>([]);

  constructor(readonly zugang: KonferenzDto) {}

  async beitreten(): Promise<void> {
    const lk = await import('livekit-client');
    const raum = new lk.Room({ adaptiveStream: false, dynacast: false });
    this.raum = raum;
    const aktualisieren = () =>
      this.teilnehmende.set(
        [...raum.remoteParticipants.values()].map((p) => ({
          identitaet: p.identity,
          name: p.name || p.identity,
          spricht: p.isSpeaking,
        })),
      );
    raum
      .on(lk.RoomEvent.TrackSubscribed, (track) => {
        if (track.kind === lk.Track.Kind.Audio) {
          const el = track.attach();
          el.hidden = true;
          document.body.appendChild(el);
          this.elemente.push(el);
        }
      })
      .on(lk.RoomEvent.TrackUnsubscribed, (track) => track.detach().forEach((el) => el.remove()))
      .on(lk.RoomEvent.ParticipantConnected, () => {
        ton(true);
        aktualisieren();
      })
      .on(lk.RoomEvent.ParticipantDisconnected, () => {
        ton(false);
        aktualisieren();
      })
      .on(lk.RoomEvent.ActiveSpeakersChanged, aktualisieren)
      .on(lk.RoomEvent.Disconnected, () => this.aufraeumen());
    await raum.connect(this.zugang.url, this.zugang.token, { autoSubscribe: true });
    this.verbunden.set(true);
    ton(true);
    aktualisieren();
  }

  /** Sprechtaste; ohne Sprechrecht wirkungslos. */
  async sprechen(an: boolean): Promise<void> {
    if (!this.raum || !this.zugang.sprechen) {
      return;
    }
    await this.raum.localParticipant.setMicrophoneEnabled(an);
    this.sendet.set(an);
  }

  async verlassen(): Promise<void> {
    if (this.raum) {
      ton(false);
    }
    await this.raum?.disconnect();
    this.aufraeumen();
  }

  private aufraeumen(): void {
    this.elemente.splice(0).forEach((el) => el.remove());
    this.raum = null;
    this.verbunden.set(false);
    this.sendet.set(false);
    this.teilnehmende.set([]);
  }
}
