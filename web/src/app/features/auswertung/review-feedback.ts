import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { feedbackAbfragen } from '../../core/api/generiert/fn/review/feedback-abfragen';
import { feedbackAnfordern } from '../../core/api/generiert/fn/review/feedback-anfordern';
import { feedbackSchliessen } from '../../core/api/generiert/fn/review/feedback-schliessen';
import { reviewlogAbfragen } from '../../core/api/generiert/fn/review/reviewlog-abfragen';
import { EinsatzlogDto } from '../../core/api/generiert/models/einsatzlog-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { logWerte } from '../einsatz/einsatz';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { FeedbackFelder, auszaehlen } from './feedback-felder';

/** Filtert Logzeilen nach einem Suchtext in Person und übersetztem Text. */
export function logFiltern(
  zeilen: readonly EinsatzlogDto[],
  suche: string,
  text: (l: EinsatzlogDto) => string,
): EinsatzlogDto[] {
  const s = suche.trim().toLowerCase();
  return s
    ? zeilen.filter((l) => `${l.person ?? ''} ${text(l)}`.toLowerCase().includes(s))
    : [...zeilen];
}

/**
 * Seitenfenster des AAR-Arbeitsplatzes (LO-17, LO-19): Einsatzfeedback anfordern, erinnern und abschliessen,
 * Übersicht und Antworten, dazu das Einsatzlog mit Suche.
 */
@Component({
  selector: 'sw-review-feedback',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    DatePipe,
    FormsModule,
    Karte,
    Meldung,
    FeedbackFelder,
  ],
  template: `
    <sw-karte *transloco="let t">
      <div class="reiter" role="tablist">
        @for (r of reiter; track r) {
          <button
            type="button"
            role="tab"
            [class.aktiv]="aktiv() === r"
            [attr.aria-selected]="aktiv() === r"
            (click)="aktiv.set(r)"
            [attr.data-test]="'reiter-' + r"
          >
            {{ t('review.reiter_' + r) }}
          </button>
        }
      </div>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="fb-meldung">{{
          t(m.text, { anzahl: benachrichtigt() })
        }}</sw-meldung>
      }

      @if (aktiv() === 'feedback') {
        @if (daten.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        @if (daten.value(); as d) {
          @if (!d.an) {
            <p class="hinweis" data-test="fb-aus">{{ t('review.feedback_aus') }}</p>
          } @else {
            @if (d.anfrage; as a) {
              <p data-test="fb-stand">
                <span class="chip" [class.ok]="a.offen">{{
                  t(a.offen ? 'review.feedback_offen' : 'review.feedback_geschlossen')
                }}</span>
                {{
                  t('review.feedback_stand', {
                    beantwortet: a.beantwortet,
                    gefragt: a.gefragt,
                    bis: (a.bis | date: 'dd.MM.yyyy') ?? '',
                  })
                }}
              </p>
              <p class="hinweis">
                {{
                  t(a.von ? 'review.feedback_von' : 'review.feedback_automatisch', {
                    datum: (a.erstellt | date: 'dd.MM.yyyy HH:mm') ?? '',
                    person: a.von ?? '',
                  })
                }}
                @if (a.erinnert) {
                  ·
                  {{
                    t('review.feedback_erinnert', {
                      datum: (a.erinnert | date: 'dd.MM.yyyy HH:mm') ?? '',
                    })
                  }}
                }
              </p>
              @if (a.mitteilung) {
                <p translate="no" class="mitteilung">{{ a.mitteilung }}</p>
              }
              @if (a.ausstehend.length) {
                <p class="hinweis" data-test="fb-ausstehend">
                  {{ t('review.feedback_ausstehend') }}:
                  <span translate="no">{{ a.ausstehend.join(', ') }}</span>
                </p>
              }
            } @else {
              <p class="hinweis" data-test="fb-keine-anfrage">
                {{ t('review.feedback_keine_anfrage', { personen: d.personen }) }}
              </p>
            }

            @if (d.darfAnfordern) {
              <form
                swAenderungen
                (ngSubmit)="anfordern()"
                class="anfordern"
                data-test="fb-anfordern-form"
              >
                <label>
                  {{ t('review.feedback_tage') }}
                  <input
                    type="number"
                    min="1"
                    max="90"
                    [(ngModel)]="tage"
                    name="tage"
                    data-test="fb-tage"
                  />
                </label>
                <label>
                  {{ t('review.feedback_mitteilung') }}
                  <textarea
                    rows="2"
                    maxlength="500"
                    [(ngModel)]="mitteilung"
                    name="mitteilung"
                    data-test="fb-mitteilung"
                  ></textarea>
                </label>
                <div class="knoepfe">
                  <button type="submit" [disabled]="aktion.laeuft()" data-test="fb-anfordern">
                    {{ t(d.anfrage ? 'review.feedback_erinnern' : 'review.feedback_anfordern') }}
                  </button>
                  @if (d.anfrage?.offen) {
                    <button
                      type="button"
                      (click)="schliessen()"
                      [disabled]="aktion.laeuft()"
                      data-test="fb-schliessen"
                    >
                      {{ t('review.feedback_schliessen') }}
                    </button>
                  }
                </div>
              </form>
            }

            @if (d.antworten.length) {
              <h4>{{ t('review.feedback_uebersicht') }}</h4>
              <table class="liste" data-test="fb-uebersicht">
                <tbody>
                  @for (z of uebersicht(); track z.feld.id) {
                    <tr>
                      <th>{{ z.feld.bezeichnung }}</th>
                      <td>
                        @for (w of z.werte; track w.wert) {
                          <span class="chip"
                            >{{ z.feld.art === 'check' ? t('review.ja') : w.wert }}
                            {{ w.anzahl }}</span
                          >
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
              <h4>{{ t('review.feedback') }}</h4>
              @for (a of d.antworten; track a.id) {
                <details class="antwort" data-test="fb-antwort">
                  <summary>
                    <span translate="no">{{
                      a.name ?? t('review.rueckmeldung', { n: a.nummer })
                    }}</span>
                    · {{ a.geaendert | date: 'dd.MM.yyyy HH:mm' }}
                  </summary>
                  <sw-feedback-felder
                    [felder]="d.felder"
                    [werte]="a.werte"
                    [lesend]="true"
                    [praefix]="'a' + a.nummer + '-'"
                  />
                </details>
              }
            } @else {
              <p class="hinweis">{{ t('review.feedback_keine') }}</p>
            }
          }
        }
      } @else {
        <input
          type="search"
          [ngModel]="suche()"
          (ngModelChange)="suche.set($event)"
          name="suche"
          [placeholder]="t('review.log_suche')"
          data-test="log-suche"
        />
        @if (log.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        <ol class="log" data-test="review-log">
          @for (l of gefiltert(); track l.id) {
            <li>
              <time>{{ l.zeit | date: 'dd.MM. HH:mm:ss' }}</time>
              <span translate="no">{{ l.person ?? '' }}</span>
              {{ text(l) }}
            </li>
          } @empty {
            <li class="hinweis">{{ t('review.keine') }}</li>
          }
        </ol>
      }
    </sw-karte>
  `,
  styles: `
    .reiter {
      display: flex;
      gap: 0.3rem;
      margin-bottom: 0.6rem;
    }
    .reiter .aktiv {
      font-weight: bold;
      border-color: var(--akzent, currentColor);
    }
    .anfordern {
      display: flex;
      flex-direction: column;
      gap: 0.4rem;
      margin: 0.6rem 0;
    }
    .anfordern label {
      display: flex;
      flex-direction: column;
      gap: 0.2rem;
    }
    .knoepfe {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }
    .mitteilung {
      white-space: pre-wrap;
    }
    .antwort {
      margin-bottom: 0.4rem;
    }
    .log {
      list-style: none;
      padding: 0;
      max-height: 30rem;
      overflow: auto;
    }
    .log time {
      color: var(--mut);
      margin-right: 0.5rem;
    }
    .chip {
      margin-right: 0.3rem;
    }
    .chip.ok {
      border-color: var(--ok);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewFeedback {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly reiter = ['feedback', 'log'] as const;

  /** Einsatz. */
  readonly id = input.required<string>();
  /** Antworten ohne Namen zeigen. */
  readonly anonym = input(false);

  protected readonly aktiv = signal<'feedback' | 'log'>('feedback');
  protected readonly suche = signal('');
  protected readonly benachrichtigt = signal(0);
  protected tage: number | null = null;
  protected mitteilung = '';

  protected readonly daten = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      return mandant ? { mandant, id: this.id(), anonym: this.anonym() } : undefined;
    },
    loader: ({ params }) => this.api.invoke(feedbackAbfragen, params),
  });

  protected readonly log = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      return mandant && this.aktiv() === 'log' ? { mandant, id: this.id() } : undefined;
    },
    loader: ({ params }) => this.api.invoke(reviewlogAbfragen, params),
  });

  protected readonly uebersicht = computed(() => {
    const d = this.daten.value();
    return d ? auszaehlen(d.felder, d.antworten) : [];
  });

  protected readonly gefiltert = computed(() =>
    logFiltern(this.log.value() ?? [], this.suche(), (l) => this.text(l)),
  );

  protected text(l: EinsatzlogDto): string {
    return this.transloco.translate(
      'einsatzlog.' + l.art,
      logWerte(l, (k) => this.transloco.translate(k)),
    );
  }

  protected async anfordern(): Promise<void> {
    const ok = await this.aktion.ausfuehren('review.feedback_angefordert', async () => {
      const r = await this.api.invoke(feedbackAnfordern, {
        mandant: this.kontext.kennung(),
        id: this.id(),
        body: { tage: this.tage || null, mitteilung: leer(this.mitteilung) },
      });
      this.benachrichtigt.set(Number(r.benachrichtigt));
    });
    if (ok) {
      this.mitteilung = '';
      this.daten.reload();
    }
  }

  protected async schliessen(): Promise<void> {
    const ok = await this.aktion.ausfuehren('review.feedback_abgeschlossen', () =>
      this.api.invoke(feedbackSchliessen, { mandant: this.kontext.kennung(), id: this.id() }),
    );
    if (ok) {
      this.daten.reload();
    }
  }
}
