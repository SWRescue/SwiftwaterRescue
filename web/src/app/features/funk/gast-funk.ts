import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { gastDurchsagenAbfragen } from '../../core/api/generiert/fn/kommunikation/gast-durchsagen-abfragen';
import { gastFunkAbfragen } from '../../core/api/generiert/fn/kommunikation/gast-funk-abfragen';
import { gastKonferenzToken } from '../../core/api/generiert/fn/kommunikation/gast-konferenz-token';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { Sprachwahl } from '../../shared/sprachwahl/sprachwahl';
import { Aufnahme, Funkaudio, aufnahmeformat } from './audio';
import { dauer } from './funk';
import { Konferenz } from './konferenz';

/** Abfrage der Gastseite; ohne Echtzeitkanal (keine Anmeldung). */
const GAST_INTERVALL_MS = 8000;

/**
 * Funk für Externe über einen Link (FK-10): ein Kanal, Durchsagen hören und je nach Link sprechen, Live-Konferenz.
 * Ohne Anmeldung; Namen der Einsatzkräfte sieht die Seite nicht.
 */
@Component({
  selector: 'sw-gast-funk',
  imports: [TranslocoDirective, DatePipe, Meldung, Sprachwahl],
  template: `
    <main *transloco="let t" class="seite">
      <sw-sprachwahl />
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (fehler(); as f) {
        <sw-meldung>{{ t(f) }}</sw-meldung>
      } @else if (gast.value(); as g) {
        <h1>{{ t('funk.gast_titel') }}</h1>
        <p>
          <b translate="no">{{ g.typname }}</b> · {{ t('funk.kanal') }}
          <b translate="no">{{ g.kanal }}</b>
        </p>
        <p>
          {{ t('funk.gast_als', { name: g.name }) }} ·
          {{ t(g.sprechen ? 'funk.hoeren_sprechen' : 'funk.nur_hoeren') }}
        </p>
        @if (!g.laeuft) {
          <sw-meldung art="hinweis">{{ t('funk.gast_beendet') }}</sw-meldung>
        } @else {
          <div class="zeile">
            @if (g.durchsagen && g.sprechen && aufnahmeMoeglich) {
              <button
                class="sprechtaste"
                [class.aktiv]="aufnehmend()"
                data-test="gast-sprechtaste"
                (pointerdown)="aufnehmen(g.maxSekunden, $event)"
                (pointerup)="aufnahme.stoppen()"
                (pointerleave)="aufnahme.stoppen()"
                (pointercancel)="aufnahme.stoppen()"
                (contextmenu)="$event.preventDefault()"
              >
                🎙 {{ t(aufnehmend() ? 'funk.loslassen' : 'funk.halten') }}
              </button>
            }
            @if (g.konferenz) {
              @if (konferenz(); as kf) {
                @if (kf.zugang.sprechen && kf.verbunden()) {
                  <button
                    class="sprechtaste"
                    [class.aktiv]="kf.sendet()"
                    (pointerdown)="kf.sprechen(true)"
                    (pointerup)="kf.sprechen(false)"
                    (pointerleave)="kf.sprechen(false)"
                  >
                    📡 {{ t(kf.sendet() ? 'funk.loslassen' : 'funk.halten') }}
                  </button>
                }
                <button (click)="verlassen()">{{ t('funk.verlassen') }}</button>
              } @else {
                <button [disabled]="aktion.laeuft()" (click)="beitreten()">
                  {{ t('funk.konferenz') }}
                </button>
              }
            }
          </div>
        }
        @if (g.einsatzkraefte.length) {
          <p class="hinweis">
            {{ t('funk.gast_kraefte') }}:
            <span translate="no">{{ g.einsatzkraefte.join(', ') }}</span>
          </p>
        }
        <h2>{{ t('funk.durchsagen') }}</h2>
        <ul class="durchsagen">
          @for (d of durchsagen.value() ?? []; track d.id) {
            <li>
              <small>
                {{ d.aufgenommen | date: 'shortTime' }}
                @if (d.name) {
                  · <span translate="no">{{ d.name }}</span>
                }
                · {{ dauer(d.dauerMs) }}
              </small>
              @if (d.aufnahme) {
                <button (click)="abspielen(d.id)">▶ {{ t('funk.abspielen') }}</button>
              }
              @if (d.transkript) {
                <p translate="no">{{ d.transkript }}</p>
              }
            </li>
          } @empty {
            <li class="hinweis">{{ t('funk.keine_durchsagen') }}</li>
          }
        </ul>
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </main>
  `,
  styles: `
    .durchsagen {
      list-style: none;
      padding: 0;
    }
    .durchsagen li {
      border-bottom: 1px solid var(--rand, #ccc);
      padding: 0.4rem 0;
    }
    .sprechtaste {
      min-height: 3.5rem;
      min-width: 10rem;
      touch-action: none;
      user-select: none;
    }
    .sprechtaste.aktiv {
      background: #c62828;
      color: #fff;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GastFunk {
  private readonly api = inject(Api);
  private readonly audio = inject(Funkaudio);
  protected readonly aktion = new Aktion();
  protected readonly dauer = dauer;
  protected readonly aufnahmeMoeglich = !!aufnahmeformat() && !!navigator.mediaDevices;
  protected readonly aufnahme = new Aufnahme();
  protected readonly aufnehmend = signal(false);
  protected readonly konferenz = signal<Konferenz | null>(null);
  private wiedergabe: HTMLAudioElement | null = null;

  readonly mandant = input.required<string>();
  readonly token = input.required<string>();

  private readonly params = () => ({ mandant: this.mandant(), token: this.token() });
  protected readonly gast = resource({
    params: this.params,
    loader: ({ params }) => this.api.invoke(gastFunkAbfragen, params),
  });
  protected readonly durchsagen = resource({
    params: () => (this.gast.value() ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(gastDurchsagenAbfragen, params!),
  });
  protected readonly fehler = computed(() => {
    const e = this.gast.error();
    return e ? fehlerSchluessel(e) : null;
  });

  constructor() {
    const zeitgeber = setInterval(() => {
      if (document.visibilityState === 'visible' && !this.gast.error()) {
        this.gast.reload();
        this.durchsagen.reload();
      }
    }, GAST_INTERVALL_MS);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(zeitgeber);
      this.aufnahme.stoppen();
      this.wiedergabe?.pause();
      void this.konferenz()?.verlassen();
    });
  }

  private pfad(rest: string): string {
    return `gast/funk/${encodeURIComponent(this.token())}/${rest}`;
  }

  protected async aufnehmen(maxSekunden: number | string, e: PointerEvent): Promise<void> {
    e.preventDefault();
    if (this.aufnahme.laeuft) {
      return;
    }
    let ergebnis;
    try {
      this.aufnehmend.set(true);
      ergebnis = await this.aufnahme.starten(Number(maxSekunden));
    } catch {
      this.aufnehmend.set(false);
      this.aktion.meldung.set({ text: 'funk.mikrofon_verweigert', fehler: true });
      return;
    }
    const a = await ergebnis;
    this.aufnehmend.set(false);
    if (a) {
      await this.aktion.ausfuehren(null, () =>
        this.audio.senden(this.mandant(), this.pfad('durchsagen'), a),
      );
      this.durchsagen.reload();
    }
  }

  protected async abspielen(id: string): Promise<void> {
    this.wiedergabe?.pause();
    await this.aktion.ausfuehren(null, async () => {
      this.wiedergabe = await this.audio.abspielen(
        this.mandant(),
        this.pfad(`durchsagen/${id}/audio`),
      );
    });
  }

  protected async beitreten(): Promise<void> {
    await this.aktion.ausfuehren(null, async () => {
      const kf = new Konferenz(await this.api.invoke(gastKonferenzToken, this.params()));
      this.konferenz.set(kf);
      await kf.beitreten();
    });
  }

  protected async verlassen(): Promise<void> {
    const kf = this.konferenz();
    this.konferenz.set(null);
    await kf?.verlassen();
  }
}
