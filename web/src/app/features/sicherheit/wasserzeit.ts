import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { kaelteschutzSetzen } from '../../core/api/generiert/fn/sicherheit/kaelteschutz-setzen';
import { totmannAntworten } from '../../core/api/generiert/fn/sicherheit/totmann-antworten';
import { wassertemperaturSetzen } from '../../core/api/generiert/fn/sicherheit/wassertemperatur-setzen';
import { wasserzeitBeenden } from '../../core/api/generiert/fn/sicherheit/wasserzeit-beenden';
import { wasserzeitStarten } from '../../core/api/generiert/fn/sicherheit/wasserzeit-starten';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { Sicherheitsstand, uhr } from './sicherheitsstand';

/** Einsatzkraft zur Auswahl. */
export interface Kraft {
  kontoId: string;
  name: string;
}

/**
 * Seitenfenster «Wasserzeit» (WZT-01 bis WZT-05): eigene Wasserzeit mit Kälteschutz, laufende Wasserzeiten mit Richtwert,
 * Wassertemperatur und für die Einsatzleitung Start und Ende für andere sowie offene Totmann-Meldungen (TM-04, TM-05).
 */
@Component({
  selector: 'sw-wasserzeit',
  imports: [TranslocoDirective, FormsModule, DatePipe, DecimalPipe, Meldung],
  template: `
    <ng-container *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (stand(); as s) {
        @if (s.wasserzeitAn) {
          <p data-test="wassertemperatur">
            @if (s.temperatur; as w) {
              {{ t('sicherheit.temperatur', { grad: (w.grad | number: '1.0-1') }) }}
              <small>
                · {{ t('sicherheit.quelle.' + w.quelle) }}
                @if (w.station) {
                  <span translate="no">{{ w.station }}</span>
                }
                @if (w.zeit) {
                  {{ w.zeit | date: 'shortTime' }}
                }
              </small>
            } @else {
              {{ t('sicherheit.temperatur_unbekannt') }}
            }
          </p>
          @if (leitung()) {
            <div class="zeile">
              <input
                type="number"
                min="0"
                max="35"
                step="0.5"
                [attr.aria-label]="t('sicherheit.temperatur_setzen')"
                [placeholder]="t('sicherheit.temperatur_setzen')"
                [(ngModel)]="grad"
              />
              <button [disabled]="aktion.laeuft() || grad === null" (click)="temperatur(grad)">
                {{ t('allgemein.speichern') }}
              </button>
              <button [disabled]="aktion.laeuft()" (click)="temperatur(null)">
                {{ t('sicherheit.temperatur_station') }}
              </button>
            </div>
          }
          @if (teilnehmend()) {
            <label>
              {{ t('sicherheit.kaelteschutz') }}
              <select
                data-test="kaelteschutz"
                [ngModel]="s.meinKaelteschutz"
                (ngModelChange)="schutz(null, $event)"
              >
                @for (k of s.kaelteschutze; track k) {
                  <option [value]="k">{{ t('sicherheit.schutz.' + k) }}</option>
                }
              </select>
            </label>
            @if (meine(); as w) {
              <button
                class="primaer"
                data-test="wasserzeit-ende"
                [disabled]="aktion.laeuft()"
                (click)="ende(null)"
              >
                {{ t('sicherheit.wasserzeit_ende') }}
              </button>
            } @else {
              <button
                class="primaer"
                data-test="wasserzeit-start"
                [disabled]="aktion.laeuft()"
                (click)="start(null)"
              >
                {{ t('sicherheit.wasserzeit_start') }}
              </button>
            }
          }
          <h3>{{ t('sicherheit.im_wasser') }}</h3>
          @if (!s.wasserzeiten.length) {
            <p class="hinweis">{{ t('sicherheit.niemand_im_wasser') }}</p>
          }
          <ul class="liste">
            @for (w of s.wasserzeiten; track w.id) {
              <li [class]="'stufe' + w.stufe" data-test="wasserzeit">
                <span translate="no">{{ w.name }}</span>
                <b>{{ dauer(w.start) }}</b>
                <small>
                  / {{ uhr(+w.richtwertS) }} · {{ t('sicherheit.schutz.' + w.kaelteschutz) }}
                  @if (w.automatisch) {
                    · {{ t('sicherheit.automatisch') }}
                  }
                </small>
                @if (leitung() && !w.eigene) {
                  <button [disabled]="aktion.laeuft()" (click)="ende(w.kontoId)">
                    {{ t('sicherheit.beenden') }}
                  </button>
                }
              </li>
            }
          </ul>
          @if (leitung() && andere().length) {
            <div class="zeile">
              <select [attr.aria-label]="t('sicherheit.fuer')" [(ngModel)]="fuer">
                <option [ngValue]="null">{{ t('sicherheit.fuer') }}</option>
                @for (k of andere(); track k.kontoId) {
                  <option [ngValue]="k.kontoId" translate="no">{{ k.name }}</option>
                }
              </select>
              <button [disabled]="aktion.laeuft() || !fuer" (click)="start(fuer)">
                {{ t('sicherheit.wasserzeit_start') }}
              </button>
            </div>
          }
        }
        @if (s.totmannAn && leitung()) {
          <h3>{{ t('sicherheit.totmann') }}</h3>
          @if (!s.totmann.length) {
            <p class="hinweis">{{ t('sicherheit.totmann_keine') }}</p>
          }
          <ul class="liste">
            @for (m of s.totmann; track m.id) {
              <li [class.stufe2]="m.eskaliert" data-test="totmann">
                <span translate="no">{{ m.name }}</span>
                <small>
                  {{ t('sicherheit.totmann_art.' + m.art) }} ·
                  {{ m.beginn | date: 'shortTime' }}
                </small>
                <button [disabled]="aktion.laeuft()" (click)="kontakt(m.id)">
                  {{ t('sicherheit.kontakt') }}
                </button>
              </li>
            }
          </ul>
        } @else if (s.ichUeberwacht) {
          <p class="hinweis">{{ t('sicherheit.ueberwacht') }}</p>
        }
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </ng-container>
  `,
  styles: `
    .zeile {
      display: flex;
      gap: 0.4rem;
      flex-wrap: wrap;
    }
    input,
    select {
      font-size: 16px;
    }
    label {
      display: grid;
      gap: 0.2rem;
    }
    .liste {
      list-style: none;
      padding: 0;
      display: grid;
      gap: 0.3rem;
    }
    .liste li {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
      align-items: center;
      padding: 0.3rem 0.4rem;
      border-left: 4px solid #2e7d32;
    }
    .liste li.stufe1 {
      border-color: #f9a825;
    }
    .liste li.stufe2 {
      border-color: #c62828;
    }
    .liste li button {
      margin-left: auto;
    }
    .hinweis {
      font-size: 0.85rem;
      opacity: 0.8;
    }
    h3 {
      margin: 0.4rem 0 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Wasserzeit {
  private readonly api = inject(Api);
  private readonly sicherheit = inject(Sicherheitsstand);
  protected readonly aktion = new Aktion();
  protected readonly uhr = uhr;

  readonly leitung = input(false);
  readonly teilnehmend = input(false);
  /** Eigenes Konto. */
  readonly ich = input<string | null>(null);
  /** Aktive Einsatzkräfte. */
  readonly kraefte = input<Kraft[]>([]);

  private readonly jetzt = signal(Date.now());
  protected grad: number | null = null;
  protected fuer: string | null = null;

  protected readonly stand = computed(() => {
    const s = this.sicherheit.stand.value();
    const ich = this.ich();
    return s
      ? { ...s, wasserzeiten: s.wasserzeiten.map((w) => ({ ...w, eigene: w.kontoId === ich })) }
      : null;
  });
  protected readonly meine = computed(() => this.stand()?.wasserzeiten.find((w) => w.eigene));
  protected readonly andere = computed(() => {
    const drin = new Set(this.stand()?.wasserzeiten.map((w) => w.kontoId));
    return this.kraefte().filter((k) => k.kontoId !== this.ich() && !drin.has(k.kontoId));
  });

  constructor() {
    const t = setInterval(() => this.jetzt.set(Date.now()), 1000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
  }

  protected dauer(start: string): string {
    return uhr((this.jetzt() - Date.parse(start)) / 1000);
  }

  protected start(kontoId: string | null): Promise<void> {
    return this.aufrufen(() =>
      this.api.invoke(wasserzeitStarten, { ...this.p(), body: { kontoId, kaelteschutz: null } }),
    );
  }

  protected ende(kontoId: string | null): Promise<void> {
    return this.aufrufen(() =>
      this.api.invoke(wasserzeitBeenden, { ...this.p(), body: { kontoId, kaelteschutz: null } }),
    );
  }

  protected schutz(kontoId: string | null, kaelteschutz: string): Promise<void> {
    return this.aufrufen(() =>
      this.api.invoke(kaelteschutzSetzen, { ...this.p(), body: { kontoId, kaelteschutz } }),
    );
  }

  protected temperatur(grad: number | null): Promise<void> {
    return this.aufrufen(() =>
      this.api.invoke(wassertemperaturSetzen, {
        ...this.p(),
        body: { grad: grad === null ? null : Number(grad) },
      }),
    );
  }

  protected kontakt(meldungId: string): Promise<void> {
    return this.aufrufen(() =>
      this.api.invoke(totmannAntworten, { ...this.p(), meldungId, body: { antwort: 'kontakt' } }),
    );
  }

  private p() {
    return { mandant: this.sicherheit.mandant(), id: this.sicherheit.einsatzId()! };
  }

  private async aufrufen(aufgabe: () => Promise<unknown>): Promise<void> {
    if (await this.aktion.ausfuehren(null, aufgabe)) {
      this.sicherheit.stand.reload();
    }
  }
}
