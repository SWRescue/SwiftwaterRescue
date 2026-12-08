import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiConfiguration } from '../../core/api/generiert/api-configuration';
import { DurchsageDto } from '../../core/api/generiert/models/durchsage-dto';

/** Eine fertige Aufnahme (FK-05). */
export interface Aufnahmedaten {
  daten: Blob;
  format: string;
  dauerMs: number;
  aufgenommen: string;
}

/** Bevorzugte Formate: Opus in WebM (Chrome, Firefox), sonst MP4/AAC (Safari). */
const FORMATE = ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus', 'audio/mp4'];

export function aufnahmeformat(): string | undefined {
  return typeof MediaRecorder === 'undefined'
    ? undefined
    : FORMATE.find((f) => MediaRecorder.isTypeSupported(f));
}

/** Nimmt über das Mikrofon auf, solange die Sprechtaste gedrückt ist; nach der Höchstdauer stoppt sie selbst. */
export class Aufnahme {
  private recorder: MediaRecorder | null = null;
  private teile: Blob[] = [];
  private beginn = 0;
  private zeitgeber: ReturnType<typeof setTimeout> | null = null;
  private fertig: ((a: Aufnahmedaten | null) => void) | null = null;

  get laeuft(): boolean {
    return this.recorder?.state === 'recording';
  }

  /** Startet die Aufnahme; das Ergebnis liefert das Promise nach `stoppen()` oder der Höchstdauer. */
  async starten(maxSekunden: number): Promise<Promise<Aufnahmedaten | null>> {
    const strom = await navigator.mediaDevices.getUserMedia({
      audio: { echoCancellation: true, noiseSuppression: true },
    });
    const format = aufnahmeformat();
    const recorder = new MediaRecorder(strom, format ? { mimeType: format } : undefined);
    this.recorder = recorder;
    this.teile = [];
    this.beginn = performance.now();
    const aufgenommen = new Date().toISOString();
    const ergebnis = new Promise<Aufnahmedaten | null>((r) => (this.fertig = r));
    recorder.ondataavailable = (e) => e.data.size && this.teile.push(e.data);
    recorder.onstop = () => {
      strom.getTracks().forEach((t) => t.stop());
      const dauerMs = Math.round(performance.now() - this.beginn);
      const typ = (recorder.mimeType || format || 'audio/webm').split(';')[0];
      const daten = new Blob(this.teile, { type: typ });
      // Versehentliches Tippen (unter 0,4 s) wird verworfen
      this.fertig?.(
        dauerMs < 400 || !daten.size ? null : { daten, format: typ, dauerMs, aufgenommen },
      );
      this.fertig = null;
    };
    recorder.start(250);
    this.zeitgeber = setTimeout(() => this.stoppen(), maxSekunden * 1000);
    return ergebnis;
  }

  stoppen(): void {
    if (this.zeitgeber) {
      clearTimeout(this.zeitgeber);
      this.zeitgeber = null;
    }
    if (this.recorder?.state === 'recording') {
      this.recorder.stop();
    }
    this.recorder = null;
  }
}

/**
 * Senden und Abspielen von Durchsagen. Die Aufnahme geht als Rohdaten mit Audio-Content-Type an die API; das
 * generierte `Api.invoke` kennt nur Text-Bodies, darum hier direkt über HttpClient (Token setzt der Interceptor).
 * Scheitert das Senden ohne Netz, bleibt die Aufnahme in der Warteschlange und geht mit ihrem
 * Aufnahmezeitpunkt später (FK-06).
 */
@Injectable({ providedIn: 'root' })
export class Funkaudio {
  private readonly http = inject(HttpClient);
  private readonly konfiguration = inject(ApiConfiguration);
  private readonly warteschlange: { pfad: string; a: Aufnahmedaten }[] = [];
  private nachsenden: ReturnType<typeof setInterval> | null = null;

  /** Pfad unter /api/t/{mandant}, z. B. `einsaetze/{id}/funk/durchsagen?kanal=…`. */
  async senden(mandant: string, pfad: string, a: Aufnahmedaten): Promise<DurchsageDto | null> {
    try {
      return await this.hochladen(mandant, pfad, a);
    } catch (fehler) {
      if ((fehler as { status?: number }).status === 0) {
        this.warteschlange.push({ pfad: `${mandant}|${pfad}`, a });
        this.nachsendenPlanen();
        return null;
      }
      throw fehler;
    }
  }

  get wartend(): number {
    return this.warteschlange.length;
  }

  /** Spielt eine Aufnahme ab; Pfad wie bei `senden`. */
  async abspielen(mandant: string, pfad: string): Promise<HTMLAudioElement> {
    const blob = await firstValueFrom(
      this.http.get(this.url(mandant, pfad), { responseType: 'blob' }),
    );
    const adresse = URL.createObjectURL(blob);
    const audio = new Audio(adresse);
    audio.onended = () => URL.revokeObjectURL(adresse);
    await audio.play();
    return audio;
  }

  private hochladen(mandant: string, pfad: string, a: Aufnahmedaten): Promise<DurchsageDto> {
    const trenner = pfad.includes('?') ? '&' : '?';
    const ziel = `${pfad}${trenner}dauerMs=${a.dauerMs}&aufgenommen=${encodeURIComponent(a.aufgenommen)}`;
    return firstValueFrom(
      this.http.post<DurchsageDto>(this.url(mandant, ziel), a.daten, {
        headers: new HttpHeaders({ 'Content-Type': a.format }),
      }),
    );
  }

  private url(mandant: string, pfad: string): string {
    return `${this.konfiguration.rootUrl}/api/t/${encodeURIComponent(mandant)}/${pfad}`;
  }

  private nachsendenPlanen(): void {
    if (this.nachsenden) {
      return;
    }
    this.nachsenden = setInterval(async () => {
      while (this.warteschlange.length) {
        const { pfad, a } = this.warteschlange[0];
        const [mandant, rest] = pfad.split('|');
        try {
          await this.hochladen(mandant, rest, a);
        } catch (fehler) {
          if ((fehler as { status?: number }).status === 0) {
            return;
          }
        }
        this.warteschlange.shift();
      }
      clearInterval(this.nachsenden!);
      this.nachsenden = null;
    }, 10_000);
  }
}
