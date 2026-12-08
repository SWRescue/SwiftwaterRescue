import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { notrufAusloesen } from '../../core/api/generiert/fn/sicherheit/notruf-ausloesen';
import { notrufBeenden } from '../../core/api/generiert/fn/sicherheit/notruf-beenden';
import { notrufQuittieren } from '../../core/api/generiert/fn/sicherheit/notruf-quittieren';
import { totmannAntworten } from '../../core/api/generiert/fn/sicherheit/totmann-antworten';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { Sicherheitsstand } from './sicherheitsstand';

/**
 * Notruf-Knopf (lange drücken, dann Countdown; SO-01 bis SO-03), rote Leiste der laufenden Notrufe mit «Ich komme» und
 * «Beenden» (SO-04, SO-05), Totmann-Frage an die eigene Person (TM-03) und Hinweise der Wasserzeit (WZT-05).
 */
@Component({
  selector: 'sw-sicherheitsleiste',
  imports: [TranslocoDirective, DatePipe, Meldung],
  template: `
    <ng-container *transloco="let t">
      @if (stand(); as s) {
        <div class="oben">
          @for (n of s.notrufe; track n.id) {
            <div class="sos" role="alert" data-test="notruf">
              <b>🆘 {{ t(n.automatisch ? 'sicherheit.notruf_auto' : 'sicherheit.notruf') }}:</b>
              <span translate="no">{{ n.name }}</span>
              <small>{{ n.ausgeloest | date: 'shortTime' }}</small>
              @if (n.quittiertVon) {
                <small>· {{ t('sicherheit.kommt', { name: n.quittiertVon }) }}</small>
              }
              <span class="aktionen">
                @if (!n.eigener && !n.quittiertVon && teilnehmend()) {
                  <button
                    data-test="notruf-quittieren"
                    [disabled]="aktion.laeuft()"
                    (click)="quittieren(n.id)"
                  >
                    {{ t('sicherheit.ich_komme') }}
                  </button>
                }
                @if (n.darfBeenden) {
                  <button
                    data-test="notruf-beenden"
                    [disabled]="aktion.laeuft()"
                    (click)="beenden(n.id)"
                  >
                    {{ t('sicherheit.beenden') }}
                  </button>
                }
              </span>
            </div>
          }
          @for (m of eigeneTotmann(); track m.id) {
            <div class="frage" role="alert" data-test="totmann-frage">
              <b>{{ t('sicherheit.totmann_frage') }}</b>
              <button class="primaer" [disabled]="aktion.laeuft()" (click)="ok(m.id)">
                {{ t('sicherheit.alles_ok') }}
              </button>
            </div>
          }
          @for (h of s.hinweise; track h.schluessel) {
            <div class="hinweis" role="status" [class.rot]="h.art === 'wasserzeit_richtwert'">
              {{ t('sicherheit.hinweis.' + h.art, { name: h.text }) }}
            </div>
          }
          @if (aktion.meldung(); as m) {
            <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
          }
        </div>
        @if (s.notrufAn && teilnehmend()) {
          @if (countdown() !== null) {
            <div class="countdown" role="alertdialog" data-test="notruf-countdown">
              <b>{{ t('sicherheit.countdown', { s: countdown() }) }}</b>
              <button class="primaer" (click)="abbrechen()">
                {{ t('allgemein.abbrechen') }}
              </button>
              <button class="gefahr" (click)="ausloesen()">{{ t('sicherheit.sofort') }}</button>
            </div>
          }
          <button
            class="sos-knopf"
            data-test="sos"
            [class.halten]="haelt()"
            [style.--halten]="s.notrufbedienung.haltenS + 's'"
            [attr.aria-label]="t('sicherheit.sos_hinweis', { s: s.notrufbedienung.haltenS })"
            [title]="t('sicherheit.sos_hinweis', { s: s.notrufbedienung.haltenS })"
            (pointerdown)="drueckenStart()"
            (pointerup)="drueckenEnde()"
            (pointerleave)="drueckenEnde()"
            (pointercancel)="drueckenEnde()"
            (contextmenu)="$event.preventDefault()"
            (keydown.enter)="drueckenStart()"
            (keyup.enter)="drueckenEnde()"
          >
            SOS
          </button>
        }
      }
    </ng-container>
  `,
  styles: `
    .oben {
      position: absolute;
      top: calc(max(0.6rem, env(safe-area-inset-top)) + 3.4rem);
      left: 0.6rem;
      right: 0.6rem;
      z-index: 1003;
      display: grid;
      gap: 0.3rem;
      pointer-events: none;
    }
    .oben > * {
      pointer-events: auto;
    }
    .sos,
    .frage,
    .hinweis,
    .countdown {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
      align-items: center;
      padding: 0.45rem 0.6rem;
      border-radius: 0.5rem;
      box-shadow: 0 1px 6px #0006;
    }
    .sos {
      background: #c62828;
      color: #fff;
    }
    .aktionen {
      margin-left: auto;
      display: flex;
      gap: 0.4rem;
    }
    .frage {
      background: #ffd54f;
      color: #222;
    }
    .hinweis {
      background: #fff3cd;
      color: #222;
    }
    .hinweis.rot {
      background: #ffcdd2;
    }
    .countdown {
      position: absolute;
      left: 50%;
      top: 40%;
      transform: translateX(-50%);
      z-index: 1004;
      background: #c62828;
      color: #fff;
      font-size: 1.2rem;
    }
    .sos-knopf {
      position: absolute;
      left: 0.6rem;
      bottom: max(4.2rem, calc(env(safe-area-inset-bottom) + 3.6rem));
      z-index: 1003;
      width: 3.6rem;
      height: 3.6rem;
      border-radius: 50%;
      border: 3px solid #fff;
      background: #c62828;
      color: #fff;
      font-weight: 700;
      box-shadow: 0 2px 8px #0007;
      touch-action: none;
      user-select: none;
      -webkit-user-select: none;
      background-image: linear-gradient(#ffffff55, #ffffff55);
      background-size: 0% 100%;
      background-repeat: no-repeat;
    }
    .sos-knopf.halten {
      background-size: 100% 100%;
      transition: background-size var(--halten) linear;
    }
    button.gefahr {
      background: #fff;
      color: #c62828;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Sicherheitsleiste {
  private readonly api = inject(Api);
  private readonly sicherheit = inject(Sicherheitsstand);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;

  /** Die Person nimmt am laufenden Einsatz teil. */
  readonly teilnehmend = input(false);

  protected readonly stand = computed(() => this.sicherheit.stand.value() ?? null);
  protected readonly eigeneTotmann = computed(
    () => this.stand()?.totmann.filter((m) => m.eigene && m.art === 'stillstand') ?? [],
  );
  protected readonly haelt = signal(false);
  protected readonly countdown = signal<number | null>(null);

  private halteZeit: ReturnType<typeof setTimeout> | null = null;
  private zaehler: ReturnType<typeof setInterval> | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stoppen());
  }

  protected drueckenStart(): void {
    const n = this.stand()?.notrufbedienung;
    const b = n && { haltenS: Number(n.haltenS), countdownS: Number(n.countdownS) };
    if (!b || this.countdown() !== null || this.halteZeit) {
      return;
    }
    this.haelt.set(true);
    this.halteZeit = setTimeout(() => {
      this.halteZeit = null;
      this.haelt.set(false);
      navigator.vibrate?.(200);
      if (b.countdownS > 0) {
        this.zaehlen(b.countdownS);
      } else {
        void this.ausloesen();
      }
    }, b.haltenS * 1000);
  }

  protected drueckenEnde(): void {
    if (this.halteZeit) {
      clearTimeout(this.halteZeit);
      this.halteZeit = null;
    }
    this.haelt.set(false);
  }

  protected abbrechen(): void {
    this.stoppen();
  }

  protected async ausloesen(): Promise<void> {
    this.stoppen();
    const id = this.sicherheit.einsatzId();
    if (!id) {
      return;
    }
    const ort = await Sicherheitsstand.standort();
    await this.aufrufen('sicherheit.notruf_gesendet', () =>
      this.api.invoke(notrufAusloesen, {
        mandant: this.sicherheit.mandant(),
        id,
        body: { breite: ort?.breite ?? null, laenge: ort?.laenge ?? null },
      }),
    );
  }

  protected quittieren(notrufId: string): Promise<void> {
    return this.aufrufen(null, () =>
      this.api.invoke(notrufQuittieren, {
        mandant: this.sicherheit.mandant(),
        id: this.sicherheit.einsatzId()!,
        notrufId,
      }),
    );
  }

  protected beenden(notrufId: string): Promise<void> {
    return this.aufrufen(null, () =>
      this.api.invoke(notrufBeenden, {
        mandant: this.sicherheit.mandant(),
        id: this.sicherheit.einsatzId()!,
        notrufId,
      }),
    );
  }

  protected ok(meldungId: string): Promise<void> {
    return this.aufrufen(null, () =>
      this.api.invoke(totmannAntworten, {
        mandant: this.sicherheit.mandant(),
        id: this.sicherheit.einsatzId()!,
        meldungId,
        body: { antwort: 'ok' },
      }),
    );
  }

  private zaehlen(s: number): void {
    this.countdown.set(s);
    this.zaehler = setInterval(() => {
      const n = (this.countdown() ?? 1) - 1;
      if (n <= 0) {
        void this.ausloesen();
      } else {
        this.countdown.set(n);
      }
    }, 1000);
  }

  private stoppen(): void {
    if (this.zaehler) {
      clearInterval(this.zaehler);
      this.zaehler = null;
    }
    if (this.halteZeit) {
      clearTimeout(this.halteZeit);
      this.halteZeit = null;
    }
    this.countdown.set(null);
    this.haelt.set(false);
  }

  private async aufrufen(erfolg: string | null, aufgabe: () => Promise<unknown>): Promise<void> {
    if (await this.aktion.ausfuehren(erfolg, aufgabe)) {
      this.sicherheit.stand.reload();
    }
  }
}
