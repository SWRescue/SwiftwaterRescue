import { AssistentFenster } from '../assistent/assistent-fenster';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meinLogAbfragen } from '../../core/api/generiert/fn/einsatz/mein-log-abfragen';
import { meineEinsaetzeAbfragen } from '../../core/api/generiert/fn/einsatz/meine-einsaetze-abfragen';
import { meinFeedbackSpeichern } from '../../core/api/generiert/fn/einsatz/mein-feedback-speichern';
import { meineFeedbacksAbfragen } from '../../core/api/generiert/fn/einsatz/meine-feedbacks-abfragen';
import { meineStatistikAbfragen } from '../../core/api/generiert/fn/einsatz/meine-statistik-abfragen';
import { EinsatzlogDto } from '../../core/api/generiert/models/einsatzlog-dto';
import { MeinEinsatzDto } from '../../core/api/generiert/models/mein-einsatz-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { Dateien, speichern } from '../dokumente/dateien';
import { logWerte } from '../einsatz/einsatz';
import { farbeOk } from '../lage/grundkarte';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { FeedbackFelder } from './feedback-felder';
import { Monatsbalken, StatistikFilterFelder } from './statistik-filter';
import { dateiname } from './review';
import { Art, Zeitraum, dauer, grenzen, km, minuten } from './statistik-werte';

/**
 * «Meine Einsätze» (LO-04, LO-06, LO-12): eigene Statistik, beendete Einsätze und je nach Einstellung Log, Replay und
 * das freigegebene After Action Review.
 * Die Oberfläche zeigt keine Stufen der Anonymisierung, nur den Hinweis «anonym» (LO-16).
 */
@Component({
  selector: 'sw-meine-einsaetze',
  imports: [
    TranslocoDirective,
    DatePipe,
    RouterLink,
    Karte,
    Meldung,
    StatistikFilterFelder,
    Monatsbalken,
    FormsModule,
    FeedbackFelder,
    AssistentFenster,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('meine_einsaetze.titel') }}</h2>

      <sw-karte>
        <h3>{{ t('meine_einsaetze.statistik') }}</h3>
        <sw-statistik-filter [(zeitraum)]="zeitraum" [(art)]="art" />
        @if (statistik.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        @if (statistik.value(); as s) {
          @if (s.personen[0]; as p) {
            <dl class="zahlen" data-test="meine-statistik">
              <div>
                <dt>{{ t('statistik.art_einsatz') }}</dt>
                <dd>{{ p.einsaetze }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.art_uebung') }}</dt>
                <dd>{{ p.uebungen }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.einsatzzeit') }}</dt>
                <dd>{{ dauer(p.sekunden) }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.reaktion') }}</dt>
                <dd>{{ minuten(p.reaktionMittel) }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.eintreffen') }}</dt>
                <dd>{{ minuten(p.eintreffMittel ?? null) }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.vor_ort') }}</dt>
                <dd>{{ dauer(p.vorOrtSekunden ?? 0) }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.wasserzeit') }}</dt>
                <dd>{{ dauer(p.wassersekunden ?? 0) }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.suchgebiet') }}</dt>
                <dd>{{ p.suchgebiet ?? 0 }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.fahrten') }}</dt>
                <dd>{{ p.fahrten ?? 0 }} · {{ km(+(p.fahrtMeter ?? 0)) }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.weg') }}</dt>
                <dd>{{ km(p.meter) }}</dd>
              </div>
              <div>
                <dt>{{ t('statistik.einrueckoptionen') }}</dt>
                <dd>
                  @for (o of p.einrueckoptionen; track o.name) {
                    <span class="chip"
                      ><span translate="no">{{ o.name }}</span> {{ o.anzahl }}</span
                    >
                  }
                </dd>
              </div>
            </dl>
            <sw-monatsbalken [monate]="s.monate" />
          } @else {
            <p class="hinweis">{{ t('statistik.keine') }}</p>
          }
        }
      </sw-karte>

      @if (feedbacks.value(); as fb) {
        @if (fb.anfragen.length) {
          <sw-karte data-test="mein-feedback">
            <h3>{{ t('meine_einsaetze.feedback') }}</h3>
            @if (fb.einleitung) {
              <p class="einleitung">{{ fb.einleitung }}</p>
            }
            @if (fb.anonym) {
              <p class="hinweis">{{ t('meine_einsaetze.feedback_anonym') }}</p>
            }
            @if (fbAktion.meldung(); as m) {
              <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="fb-meldung">{{
                t(m.text)
              }}</sw-meldung>
            }
            @for (a of fb.anfragen; track a.einsatzId) {
              <details [open]="!a.beantwortet" [attr.data-test]="'fb-anfrage-' + a.einsatzId">
                <summary>
                  <span class="punkt" [style.background]="farbe(a.typfarbe ?? '')"></span>
                  <span translate="no">{{ a.typname }} · {{ a.meldung }}</span>
                  · {{ a.alarmzeit | date: 'dd.MM.yyyy' }} ·
                  {{
                    t('meine_einsaetze.feedback_bis', { datum: (a.bis | date: 'dd.MM.yyyy') ?? '' })
                  }}
                  @if (a.beantwortet) {
                    <span class="chip ok">{{ t('meine_einsaetze.feedback_beantwortet') }}</span>
                  }
                </summary>
                @if (a.mitteilung) {
                  <p translate="no" class="einleitung">{{ a.mitteilung }}</p>
                }
                <form (ngSubmit)="feedbackSpeichern(a.einsatzId)">
                  <sw-feedback-felder
                    [felder]="fb.felder"
                    [werte]="fbWerte()[a.einsatzId] ?? a.werte"
                    (werteChange)="fbSetzen(a.einsatzId, $event)"
                    [praefix]="'m' + a.einsatzId + '-'"
                  />
                  <button
                    class="haupt"
                    type="submit"
                    [disabled]="fbAktion.laeuft()"
                    data-test="fb-senden"
                  >
                    {{ t('meine_einsaetze.feedback_senden') }}
                  </button>
                </form>
              </details>
            }
          </sw-karte>
        }
      }

      @if (meldung(); as m) {
        <sw-meldung data-test="mein-meldung">{{ t(m) }}</sw-meldung>
      }
      @if (liste.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (liste.value(); as d) {
        @if (d.einsicht.art === 'aus') {
          <p class="hinweis" data-test="einsicht-aus">{{ t('meine_einsaetze.aus') }}</p>
        } @else {
          @if (d.einsicht.art === 'anonym') {
            <p class="hinweis">{{ t('meine_einsaetze.anonym') }}</p>
          }
          <sw-karte>
            <div class="tabelle">
              <table class="liste" data-test="meine-einsaetze">
                <tbody>
                  @for (e of d.einsaetze; track e.id) {
                    <tr>
                      <td>
                        <span class="punkt" [style.background]="farbe(e.typfarbe)"></span>
                        <span translate="no">{{ e.typname }}</span>
                        @if (e.uebung) {
                          <span class="chip">{{ t('statistik.art_uebung') }}</span>
                        }
                      </td>
                      <td translate="no">{{ e.meldung }}</td>
                      <td>{{ e.alarmzeit | date: 'dd.MM.yyyy HH:mm' }}</td>
                      <td>
                        <span translate="no">{{ e.einrueckoption }}</span> · {{ dauer(e.sekunden) }}
                      </td>
                      <td class="knoepfe">
                        @if (knopf('log')) {
                          <button type="button" (click)="logZeigen(e.id)" data-test="mein-log">
                            {{ t('meine_einsaetze.log') }}
                          </button>
                        }
                        @if (knopf('aar') && e.reviewFreigegeben) {
                          <a [routerLink]="[e.id, 'review']" data-test="mein-review">{{
                            t('review.titel')
                          }}</a>
                        }
                        @if (e.reviewFreigegeben) {
                          @for (f of formate; track f.knopf) {
                            @if (knopf(f.knopf)) {
                              <button
                                type="button"
                                (click)="dokument(e, f.format)"
                                [attr.data-test]="'mein-review-' + f.format"
                              >
                                {{ t('review.format_' + f.format) }}
                              </button>
                            }
                          }
                        }
                        @if (e.reviewGesichert) {
                          <button
                            type="button"
                            (click)="gesichert(e)"
                            data-test="mein-review-gesichert"
                          >
                            {{ t('review.gesichert_pdf') }}
                          </button>
                        }
                        @if (knopf('replay') && e.replay) {
                          <a [routerLink]="[e.id]" data-test="mein-replay">{{
                            t('aufzeichnung.replay')
                          }}</a>
                        }
                      </td>
                    </tr>
                    @if (offen() === e.id) {
                      <tr>
                        <td colspan="5">
                          @if (log.error(); as f) {
                            <sw-meldung>{{ t(fehler(f)) }}</sw-meldung>
                          }
                          <sw-assistent funktion="log" [einsatzId]="e.id" [meine]="true" />
                          <ol class="log" data-test="mein-log-liste">
                            @for (l of log.value() ?? []; track l.id) {
                              <li>
                                <time>{{ l.zeit | date: 'HH:mm:ss' }}</time>
                                <span translate="no">{{ l.person ?? '' }}</span>
                                {{ t('einsatzlog.' + l.art, werte(l)) }}
                              </li>
                            }
                          </ol>
                        </td>
                      </tr>
                    }
                  } @empty {
                    <tr>
                      <td class="hinweis">{{ t('meine_einsaetze.keine') }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </sw-karte>
        }
      }
    </section>
  `,
  styles: `
    .zahlen {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem 1.5rem;
    }
    .zahlen dt {
      color: var(--mut);
      font-size: 0.85rem;
    }
    .zahlen dd {
      margin: 0;
      font-size: 1.2rem;
    }
    .log {
      list-style: none;
      padding: 0;
      max-height: 20rem;
      overflow: auto;
    }
    .log time {
      color: var(--mut);
      margin-right: 0.5rem;
    }
    .chip {
      margin-left: 0.3rem;
    }
    .chip.ok {
      border-color: var(--ok);
    }
    .einleitung {
      white-space: pre-wrap;
    }
    details {
      margin-bottom: 0.6rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeineEinsaetze {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  private readonly dateien = inject(Dateien);
  protected readonly fehler = fehlerSchluessel;
  protected readonly farbe = (f: string) => farbeOk(f);
  protected readonly dauer = dauer;
  protected readonly minuten = minuten;
  protected readonly km = km;

  protected readonly zeitraum = signal<Zeitraum>({ art: 'gesamt' });
  protected readonly art = signal<Art>('alle');
  protected readonly offen = signal<string | null>(null);
  protected readonly formate = [
    { knopf: 'aar_word', format: 'docx' },
    { knopf: 'aar_pdf', format: 'pdf' },
  ];
  protected readonly meldung = signal<string | null>(null);

  protected readonly statistik = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      return mandant ? { mandant, ...grenzen(this.zeitraum()), art: this.art() } : undefined;
    },
    loader: ({ params }) => this.api.invoke(meineStatistikAbfragen, params),
  });
  protected readonly liste = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineEinsaetzeAbfragen, { mandant }),
  });
  protected readonly log = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      const id = this.offen();
      return mandant && id ? { mandant, id } : undefined;
    },
    loader: ({ params }) => this.api.invoke(meinLogAbfragen, params),
  });

  /** Offene Feedback-Anfragen an mich (LO-17). */
  protected readonly feedbacks = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineFeedbacksAbfragen, { mandant }),
  });
  protected readonly fbAktion = new Aktion();
  /** Ungespeicherte Eingaben je Einsatz. */
  protected readonly fbWerte = signal<Record<string, Record<string, string>>>({});

  protected fbSetzen(einsatzId: string, werte: Record<string, string>): void {
    this.fbWerte.update((w) => ({ ...w, [einsatzId]: werte }));
  }

  protected async feedbackSpeichern(einsatzId: string): Promise<void> {
    const bisher = this.feedbacks.value()?.anfragen.find((a) => a.einsatzId === einsatzId);
    const werte = this.fbWerte()[einsatzId] ?? bisher?.werte ?? {};
    const ok = await this.fbAktion.ausfuehren('meine_einsaetze.feedback_gesendet', () =>
      this.api.invoke(meinFeedbackSpeichern, {
        mandant: this.kontext.kennung(),
        id: einsatzId,
        body: { werte },
      }),
    );
    if (ok) {
      this.fbWerte.update((w) => {
        const neu = { ...w };
        delete neu[einsatzId];
        return neu;
      });
      this.feedbacks.reload();
    }
  }

  private readonly knoepfe = computed(() => new Set(this.liste.value()?.einsicht.knoepfe ?? []));

  protected knopf(k: string): boolean {
    return this.knoepfe().has(k);
  }

  protected logZeigen(id: string): void {
    this.offen.update((o) => (o === id ? null : id));
  }

  /** Review als Word oder PDF in der eigenen Sprache (LO-12). */
  protected dokument(e: MeinEinsatzDto, format: string): Promise<void> {
    const sprache = this.transloco.getActiveLang();
    return this.laden(
      `meine/einsaetze/${e.id}/review/dokument?format=${format}&sprache=${sprache}`,
      dateiname(e, format),
    );
  }

  /** Gesichertes PDF (LO-14). */
  protected gesichert(e: MeinEinsatzDto): Promise<void> {
    return this.laden(`meine/einsaetze/${e.id}/review/gesichert`, dateiname(e, 'pdf'));
  }

  private async laden(pfad: string, name: string): Promise<void> {
    this.meldung.set(null);
    try {
      speichern(await this.dateien.laden(this.kontext.kennung(), pfad), name, false);
    } catch (f) {
      this.meldung.set(fehlerSchluessel(f));
    }
  }

  protected werte(l: EinsatzlogDto): Record<string, string> {
    return logWerte(l, (k) => this.transloco.translate(k));
  }
}
