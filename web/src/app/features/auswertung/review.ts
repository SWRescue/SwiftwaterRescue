import { AssistentFenster } from '../assistent/assistent-fenster';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meinReviewAbfragen } from '../../core/api/generiert/fn/einsatz/mein-review-abfragen';
import { reviewAbfragen } from '../../core/api/generiert/fn/review/review-abfragen';
import { reviewSpeichern } from '../../core/api/generiert/fn/review/review-speichern';
import { reviewStatusSetzen } from '../../core/api/generiert/fn/review/review-status-setzen';
import { reviewbildBeschriften } from '../../core/api/generiert/fn/review/reviewbild-beschriften';
import { reviewbildEntfernen } from '../../core/api/generiert/fn/review/reviewbild-entfernen';
import { reviewbildHinzufuegen } from '../../core/api/generiert/fn/review/reviewbild-hinzufuegen';
import { ReviewDto } from '../../core/api/generiert/models/review-dto';
import { ReviewbildDto } from '../../core/api/generiert/models/reviewbild-dto';
import { ReviewfeldDto } from '../../core/api/generiert/models/reviewfeld-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { Dateien, speichern } from '../dokumente/dateien';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { FeedbackFelder } from './feedback-felder';
import { ReviewFeedback } from './review-feedback';
import { dauer } from './statistik-werte';

/** Höchstgrösse eines Bildes (wie der Server, LO-13). */
export const BILD_MAX = 3 * 1024 * 1024;

/** Zustand als Kurzform für Texte und erlaubte Dokumente (`format:zustand`). */
export function zustand(r: Pick<ReviewDto, 'status' | 'vorhanden'>): 'wip' | 'rel' | 'nr' {
  const s = Number(r.status);
  return s === 1 ? 'rel' : s === 2 ? 'nr' : 'wip';
}

/** Dateiname wie auf dem Server: AAR_<Datum>_<Typ>.<format>. */
export function dateiname(r: Pick<ReviewDto, 'alarmzeit' | 'typname'>, format: string): string {
  const typ = r.typname.replace(/[^\p{L}\p{N}_-]+/gu, '_');
  return `AAR_${r.alarmzeit.slice(0, 10)}_${typ}.${format}`;
}

/** Fügt eine Bildmarke an der Schreibmarke ein (eigene Zeile). */
export function markeEinfuegen(text: string, marke: string, pos: number | null): string {
  const p = pos ?? text.length;
  const vor = text.slice(0, p);
  const nach = text.slice(p);
  const a = vor && !vor.endsWith('\n') ? '\n' : '';
  const b = nach && !nach.startsWith('\n') ? '\n' : '';
  return `${vor}${a}${marke}${b}${nach}`;
}

/**
 * After Action Review eines beendeten Einsatzes (LO-13): Formular nach der Einrichtung, Bilder, Freigabe und
 * Dokumente. Unter «Meine Einsätze» nur lesend (LO-12).
 */
@Component({
  selector: 'sw-review',
  imports: [
    TranslocoDirective,
    DatePipe,
    NgTemplateOutlet,
    FormsModule,
    RouterLink,
    Karte,
    Meldung,
    FeedbackFelder,
    ReviewFeedback,
    AssistentFenster,
  ],
  template: `
    <section *transloco="let t">
      <p>
        <a [routerLink]="meine() ? '../..' : '../../statistik'" data-test="review-zurueck"
          >← {{ t(meine() ? 'meine_einsaetze.titel' : 'statistik.titel') }}</a
        >
        @if (!meine() && darfReplay()) {
          ·
          <a [routerLink]="['../../aufzeichnungen', id()]" data-test="review-replay">{{
            t('aufzeichnung.replay')
          }}</a>
        }
      </p>
      @if (daten.error(); as e) {
        <sw-meldung data-test="review-fehler">{{ t(fehler(e)) }}</sw-meldung>
        @if (!meine() && darfArchiv() && fehler(e) === 'fehler.review.gesichert') {
          <button type="button" (click)="gesichert()" data-test="review-gesichert">
            {{ t('review.gesichert_pdf') }}
          </button>
        }
      }
      @if (daten.value(); as r) {
        <h2>{{ r.einrichtung.titel }}</h2>
        <p>
          <span translate="no">{{ r.typname }}</span>
          @if (r.uebung) {
            <span class="chip">{{ t('statistik.art_uebung') }}</span>
          }
          · <span translate="no">{{ r.meldung }}</span> ·
          {{ r.alarmzeit | date: 'dd.MM.yyyy HH:mm' }}
        </p>
        <p class="hinweis" data-test="review-status">
          <span class="chip" [class.ok]="zustand(r) === 'rel'">{{
            t('review.status_' + zustand(r))
          }}</span>
          @if (r.freigegeben) {
            {{
              t('review.freigegeben_von', {
                datum: (r.freigegeben | date: 'dd.MM.yyyy HH:mm') ?? '',
                person: r.freigegebenVon ?? '',
              })
            }}
          } @else if (r.geaendert) {
            {{
              t('review.geaendert_von', {
                datum: (r.geaendert | date: 'dd.MM.yyyy HH:mm') ?? '',
                person: r.geaendertVon ?? '',
              })
            }}
          }
        </p>
        @if (aktion.meldung(); as m) {
          <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
            t(m.text)
          }}</sw-meldung>
        }

        @if (bearbeitbar()) {
          <sw-assistent
            funktion="aar"
            [einsatzId]="id()"
            [uebernehmbar]="true"
            [mitFragen]="false"
            (uebernommen)="entwuerfe($event)"
          />
        }
        <sw-assistent funktion="log" [einsatzId]="id()" [meine]="meine()" />

        <div class="arbeitsplatz" [class.mit-seite]="!meine()">
          <div class="haupt-spalte">
            <sw-karte>
              <h3>{{ t('review.dokumente') }}</h3>
              <div class="knoepfe">
                <select
                  [(ngModel)]="sprache"
                  name="sprache"
                  [attr.aria-label]="t('review.sprache')"
                >
                  @for (s of sprachen; track s) {
                    <option [value]="s">{{ s.toUpperCase() }}</option>
                  }
                </select>
                @if (!meine()) {
                  <label>
                    <input
                      type="checkbox"
                      [ngModel]="anonym()"
                      (ngModelChange)="anonym.set($event)"
                      name="anonym"
                      data-test="anonym"
                    />
                    {{ t('review.anonym') }}
                  </label>
                }
                @for (f of formate; track f) {
                  <button
                    type="button"
                    [disabled]="!erlaubt(r, f) || aktion.laeuft()"
                    (click)="herunterladen(r, f)"
                    [attr.data-test]="'dokument-' + f"
                  >
                    {{ t('review.format_' + f) }}
                  </button>
                }
              </div>
              @if (!formate.some(erlaubtFuer(r))) {
                <p class="hinweis">{{ t('review.dokumente_nicht_erlaubt') }}</p>
              }
            </sw-karte>

            <form (ngSubmit)="speichernUnd(false)" data-test="review-form">
              <sw-karte>
                @for (f of r.einrichtung.felder; track f.id) {
                  @switch (f.art) {
                    @case ('head') {
                      <h3>{{ f.bezeichnung }}</h3>
                    }
                    @case ('img') {
                      <fieldset>
                        <legend>{{ f.bezeichnung }}</legend>
                        @if (f.hinweis) {
                          <p class="hinweis">{{ f.hinweis }}</p>
                        }
                        <ng-container
                          *ngTemplateOutlet="bilderListe; context: { $implicit: f, r: r }"
                        ></ng-container>
                      </fieldset>
                    }
                    @default {
                      <div class="feld" [attr.data-test]="'feld-' + f.id">
                        <label [for]="'r-' + f.id">{{ f.bezeichnung }}</label>
                        @if (f.hinweis) {
                          <small class="hinweis">{{ f.hinweis }}</small>
                        }
                        @if (!bearbeitbar()) {
                          <span class="wert">{{ anzeige(f) }}</span>
                        } @else {
                          @switch (f.art) {
                            @case ('area') {
                              <textarea
                                [id]="'r-' + f.id"
                                rows="5"
                                [ngModel]="wert(f)"
                                (ngModelChange)="setzen(f, $event)"
                                [name]="f.id!"
                                (blur)="pos[f.id!] = $any($event.target).selectionStart"
                              ></textarea>
                            }
                            @case ('select') {
                              <select
                                [id]="'r-' + f.id"
                                [ngModel]="wert(f)"
                                (ngModelChange)="setzen(f, $event)"
                                [name]="f.id!"
                              >
                                <option value=""></option>
                                @for (o of f.optionen ?? []; track o) {
                                  <option [value]="o">{{ o }}</option>
                                }
                              </select>
                            }
                            @case ('check') {
                              <input
                                [id]="'r-' + f.id"
                                type="checkbox"
                                [checked]="wert(f) === '1'"
                                (change)="setzen(f, $any($event.target).checked ? '1' : '')"
                              />
                            }
                            @default {
                              <input
                                [id]="'r-' + f.id"
                                [type]="eingabeTyp(f.art)"
                                [step]="f.art === 'number' ? 'any' : null"
                                [ngModel]="wert(f)"
                                (ngModelChange)="setzen(f, $event)"
                                [name]="f.id!"
                              />
                            }
                          }
                        }
                      </div>
                      @if (f.art === 'area') {
                        <ng-container
                          *ngTemplateOutlet="bilderListe; context: { $implicit: f, r: r }"
                        ></ng-container>
                      }
                    }
                  }
                }
                @if (bearbeitbar()) {
                  <div class="knoepfe">
                    <button
                      class="haupt"
                      type="submit"
                      [disabled]="aktion.laeuft()"
                      data-test="speichern"
                    >
                      {{ t('allgemein.speichern') }}
                    </button>
                    @if (r.darfFreigeben) {
                      <button
                        type="button"
                        (click)="speichernUnd(true)"
                        [disabled]="aktion.laeuft()"
                        data-test="freigeben"
                      >
                        {{ t('review.speichern_freigeben') }}
                      </button>
                    }
                  </div>
                }
              </sw-karte>
            </form>

            @if (!meine() && (r.darfBearbeiten || r.darfFreigeben)) {
              <sw-karte>
                <h3>{{ t('review.status') }}</h3>
                <div class="knoepfe">
                  @if (zustand(r) !== 'nr' && (zustand(r) !== 'rel' || r.darfFreigeben)) {
                    <button type="button" (click)="status(2)" data-test="nicht-relevant">
                      {{ t('review.nicht_relevant') }}
                    </button>
                  }
                  @if (zustand(r) !== 'wip' && (zustand(r) !== 'rel' || r.darfFreigeben)) {
                    <button type="button" (click)="status(0)" data-test="in-arbeit">
                      {{ t('review.wieder_in_arbeit') }}
                    </button>
                  }
                  @if (zustand(r) !== 'rel' && r.darfFreigeben) {
                    <button type="button" (click)="status(1)" data-test="status-freigeben">
                      {{ t('review.freigeben') }}
                    </button>
                  }
                </div>
              </sw-karte>
            }

            @if (r.einrichtung.abschnitte.includes('people')) {
              <sw-karte>
                <h3>{{ t('review.einsatzkraefte') }}</h3>
                <table class="liste" data-test="review-personen">
                  <tbody>
                    @for (p of r.einsatzkraefte; track $index) {
                      <tr>
                        <td translate="no">{{ p.name }}</td>
                        <td translate="no">{{ p.einrueckoption ?? '' }}</td>
                        <td>{{ p.angenommen | date: 'HH:mm' }}</td>
                        <td>{{ dauer(p.sekunden) }}</td>
                      </tr>
                    } @empty {
                      <tr>
                        <td class="hinweis">{{ t('review.keine') }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </sw-karte>
            }
            @for (a of eintragAbschnitte; track a.code) {
              @if (r.einrichtung.abschnitte.includes(a.code)) {
                <sw-karte>
                  <h3>{{ t(a.titel) }}</h3>
                  <ul [attr.data-test]="'review-' + a.code">
                    @for (x of a.liste(r); track $index) {
                      <li>
                        <strong translate="no">{{ x.name }}</strong>
                        @if (x.zeit) {
                          · {{ x.zeit | date: 'HH:mm' }}
                        }
                        @if (x.beschreibung) {
                          <br /><span translate="no">{{ x.beschreibung }}</span>
                        }
                      </li>
                    } @empty {
                      <li class="hinweis">{{ t('review.keine') }}</li>
                    }
                  </ul>
                </sw-karte>
              }
            }

            @for (a of tabellenAbschnitte; track a) {
              @if (r.einrichtung.abschnitte.includes(a)) {
                <sw-karte [attr.data-test]="'review-' + a">
                  <h3>{{ t('review.abschnitt_' + a) }}</h3>
                  @for (tab of tabellen(r, a); track $index) {
                    @if (tab.titel !== 'review.abschnitt_' + a) {
                      <h4>{{ t(tab.titel) }}</h4>
                    }
                    <div class="tabelle">
                      <table class="liste">
                        <thead>
                          <tr>
                            @for (s of tab.spalten; track $index) {
                              <th>{{ t(s) }}</th>
                            }
                          </tr>
                        </thead>
                        <tbody>
                          @for (z of tab.zeilen; track $index) {
                            <tr>
                              @for (c of z; track $index) {
                                @if (c.zeit) {
                                  <td>{{ c.zeit | date: 'dd.MM. HH:mm' }}</td>
                                } @else if (c.sekunden !== null && c.sekunden !== undefined) {
                                  <td>{{ dauer(c.sekunden) }}</td>
                                } @else if (c.schluessel) {
                                  <td>{{ c.text ? t(c.text) : '' }}</td>
                                } @else {
                                  <td translate="no">{{ c.text ?? '' }}</td>
                                }
                              }
                            </tr>
                          }
                        </tbody>
                      </table>
                    </div>
                  } @empty {
                    <p class="hinweis">{{ t('review.keine') }}</p>
                  }
                </sw-karte>
              }
            }

            @if (meine() && r.einrichtung.abschnitte.includes('fb') && r.feedback.length) {
              <sw-karte>
                <h3>{{ t('review.feedback') }}</h3>
                @for (a of r.feedback; track a.id) {
                  <details data-test="review-fb-antwort">
                    <summary translate="no">
                      {{ a.name ?? t('review.rueckmeldung', { n: a.nummer }) }}
                    </summary>
                    <sw-feedback-felder
                      [felder]="r.einrichtung.feedback?.felder ?? []"
                      [werte]="a.werte"
                      [lesend]="true"
                      [praefix]="'a' + a.nummer + '-'"
                    />
                  </details>
                }
              </sw-karte>
            }
          </div>
          @if (!meine()) {
            <aside class="seite">
              <sw-review-feedback [id]="id()" [anonym]="anonym()" />
            </aside>
          }
        </div>

        <ng-template #bilderListe let-f let-r="r">
          <div class="bilder">
            @for (b of bilderVon(r, f.id); track b.id) {
              <figure [attr.data-test]="'bild-' + f.id">
                @if (urls()[b.id]; as u) {
                  <img [src]="u" [alt]="b.beschriftung ?? ''" />
                }
                @if (bearbeitbar()) {
                  <input
                    [value]="b.beschriftung ?? ''"
                    (change)="beschriften(b, $any($event.target).value)"
                    [placeholder]="t('review.beschriftung')"
                    maxlength="300"
                    data-test="beschriftung"
                  />
                  <div class="knoepfe">
                    @if (f.art === 'area') {
                      <button type="button" (click)="marke(f, b)" data-test="marke">
                        {{ t('review.marke') }}
                      </button>
                    }
                    <button type="button" (click)="entfernen(b)" data-test="bild-entfernen">
                      {{ t('allgemein.entfernen') }}
                    </button>
                  </div>
                } @else if (b.beschriftung) {
                  <figcaption translate="no">{{ b.beschriftung }}</figcaption>
                }
              </figure>
            }
          </div>
          @if (bearbeitbar()) {
            <label class="hochladen">
              {{ t('review.bild_hinzufuegen') }}
              <input
                type="file"
                accept="image/png,image/jpeg"
                (change)="hochladen(f, $event)"
                [attr.data-test]="'hochladen-' + f.id"
              />
            </label>
          }
        </ng-template>
      }
    </section>
  `,
  styles: `
    .tabelle {
      overflow-x: auto;
    }
    .arbeitsplatz.mit-seite {
      display: grid;
      gap: 1rem;
    }
    @media (min-width: 70rem) {
      .arbeitsplatz.mit-seite {
        grid-template-columns: minmax(0, 3fr) minmax(18rem, 2fr);
        align-items: start;
      }
      .seite {
        position: sticky;
        top: 0.5rem;
        max-height: calc(100vh - 1rem);
        overflow: auto;
      }
    }
    .feld {
      display: flex;
      flex-direction: column;
      gap: 0.2rem;
      margin-bottom: 0.8rem;
    }
    .feld .wert {
      white-space: pre-wrap;
    }
    fieldset {
      margin-bottom: 0.8rem;
    }
    .knoepfe {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
      align-items: center;
    }
    .bilder {
      display: flex;
      flex-wrap: wrap;
      gap: 0.8rem;
      margin-bottom: 0.5rem;
    }
    figure {
      margin: 0;
      max-width: 14rem;
      display: flex;
      flex-direction: column;
      gap: 0.3rem;
    }
    figure img {
      max-width: 14rem;
      max-height: 10rem;
      object-fit: contain;
      background: #fff;
    }
    .hochladen {
      display: block;
      margin-bottom: 0.8rem;
    }
    .chip.ok {
      border-color: var(--ok);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Review {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly dateien = inject(Dateien);
  private readonly transloco = inject(TranslocoService);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly dauer = dauer;
  protected readonly zustand = zustand;
  protected readonly formate = ['docx', 'pdf'] as const;
  protected readonly sprachen = ['de', 'en', 'fr', 'it'];
  protected readonly darfArchiv = this.kontext.darf('aar_arch');
  protected readonly darfReplay = this.kontext.darf('stats');

  /** Einsatz. */
  readonly id = input.required<string>();
  /** Aufruf aus «Meine Einsätze»: nur lesen. */
  readonly meine = input(false);

  protected sprache = this.transloco.getActiveLang();
  protected readonly anonym = signal(false);
  /** Letzte Schreibmarke je mehrzeiligem Feld, für Bildmarken. */
  protected readonly pos: Record<string, number | null> = {};
  protected readonly werte = signal<Record<string, string>>({});
  protected readonly urls = signal<Record<string, string>>({});

  protected readonly eintragAbschnitte = [
    { code: 'res', titel: 'review.rettlinge', liste: (r: ReviewDto) => r.rettlinge },
    { code: 'ext', titel: 'review.externe', liste: (r: ReviewDto) => r.externe },
  ];

  protected readonly tabellenAbschnitte = ['wt', 'st', 'chk'];

  protected tabellen(r: ReviewDto, abschnitt: string) {
    return r.tabellen.filter((x) => x.abschnitt === abschnitt);
  }

  protected readonly daten = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      return mandant ? { mandant, id: this.id(), meine: this.meine() } : undefined;
    },
    loader: ({ params }) =>
      params.meine
        ? this.api.invoke(meinReviewAbfragen, { mandant: params.mandant, id: params.id })
        : this.api.invoke(reviewAbfragen, { mandant: params.mandant, id: params.id }),
  });

  protected readonly bearbeitbar = computed(
    () => !this.meine() && !!this.daten.value()?.darfBearbeiten,
  );

  constructor() {
    effect(() => {
      const r = this.daten.value();
      if (r) {
        this.werte.set({ ...r.werte });
        void this.bilderLaden(r);
      }
    });
    inject(DestroyRef).onDestroy(() => {
      for (const u of Object.values(this.urls())) {
        URL.revokeObjectURL(u);
      }
    });
  }

  private basis(): string {
    return this.meine() ? `meine/einsaetze/${this.id()}/review` : `verwaltung/reviews/${this.id()}`;
  }

  private async bilderLaden(r: ReviewDto): Promise<void> {
    const mandant = this.kontext.kennung();
    for (const b of r.bilder) {
      if (this.urls()[b.id]) {
        continue;
      }
      try {
        const blob = await this.dateien.laden(mandant, `${this.basis()}/bilder/${b.id}`);
        this.urls.update((u) => ({ ...u, [b.id]: URL.createObjectURL(blob) }));
      } catch {
        // Ein fehlendes Bild verhindert das Formular nicht.
      }
    }
  }

  protected erlaubt(r: ReviewDto, format: string): boolean {
    return r.einrichtung.downloads.includes(`${format}:${zustand(r)}`);
  }

  protected erlaubtFuer(r: ReviewDto): (format: string) => boolean {
    return (f) => this.erlaubt(r, f);
  }

  protected bilderVon(r: ReviewDto, feld: string): ReviewbildDto[] {
    return r.bilder.filter((b) => b.feldId === feld);
  }

  protected wert(f: ReviewfeldDto): string {
    return this.werte()[f.id ?? ''] ?? '';
  }

  protected anzeige(f: ReviewfeldDto): string {
    const w = this.wert(f);
    if (f.art === 'check') {
      return this.transloco.translate(w === '1' ? 'review.ja' : 'review.nein');
    }
    // Marken ohne Bildanzeige ausblenden
    return w.replace(/\[Bild [0-9a-f-]{36}\]\n?/gi, '').trim() || '–';
  }

  protected eingabeTyp(art: string): string {
    return art === 'date' || art === 'time' || art === 'number' ? art : 'text';
  }

  protected setzen(f: ReviewfeldDto, wert: unknown): void {
    this.werte.update((w) => ({ ...w, [f.id ?? '']: String(wert ?? '') }));
  }

  /** Entwürfe des AI-Assistenten nur in leere Felder übernehmen (AI-03); gespeichert wird erst mit «Speichern». */
  protected entwuerfe(felder: Record<string, string>): void {
    this.werte.update((w) => {
      const neu = { ...w };
      for (const [id, text] of Object.entries(felder)) {
        if (!neu[id]?.trim()) {
          neu[id] = text;
        }
      }
      return neu;
    });
  }

  protected marke(f: ReviewfeldDto, b: ReviewbildDto): void {
    const id = f.id ?? '';
    this.werte.update((w) => ({
      ...w,
      [id]: markeEinfuegen(w[id] ?? '', `[Bild ${b.id}]`, this.pos[id] ?? null),
    }));
  }

  protected async speichernUnd(freigeben: boolean): Promise<void> {
    const ok = await this.aktion.ausfuehren(
      freigeben ? 'review.freigegeben' : 'organisation.gespeichert',
      () =>
        this.api.invoke(reviewSpeichern, {
          mandant: this.kontext.kennung(),
          id: this.id(),
          body: { werte: this.werte(), freigeben },
        }),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected async status(status: number): Promise<void> {
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(reviewStatusSetzen, {
        mandant: this.kontext.kennung(),
        id: this.id(),
        body: { status },
      }),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected async hochladen(f: ReviewfeldDto, ev: Event): Promise<void> {
    const feld = ev.target as HTMLInputElement;
    const datei = feld.files?.[0];
    feld.value = '';
    if (!datei) {
      return;
    }
    if (datei.size > BILD_MAX) {
      this.aktion.meldung.set({ text: 'fehler.review.bild_ungueltig', fehler: true });
      return;
    }
    // Ungespeicherte Eingaben zuerst sichern, das Neuladen überschreibt sonst das Formular
    const ok = await this.aktion.ausfuehren(null, async () => {
      await this.api.invoke(reviewSpeichern, {
        mandant: this.kontext.kennung(),
        id: this.id(),
        body: { werte: this.werte(), freigeben: false },
      });
      await this.api.invoke(reviewbildHinzufuegen, {
        mandant: this.kontext.kennung(),
        id: this.id(),
        body: { feldId: f.id ?? '', daten: await dataUrl(datei), beschriftung: null },
      });
    });
    if (ok) {
      this.daten.reload();
    }
  }

  protected async beschriften(b: ReviewbildDto, text: string): Promise<void> {
    await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(reviewbildBeschriften, {
        mandant: this.kontext.kennung(),
        id: this.id(),
        bild: b.id,
        body: { beschriftung: text.trim() || null },
      }),
    );
  }

  protected async entfernen(b: ReviewbildDto): Promise<void> {
    const ok = await this.aktion.ausfuehren(null, () =>
      this.api.invoke(reviewbildEntfernen, {
        mandant: this.kontext.kennung(),
        id: this.id(),
        bild: b.id,
      }),
    );
    if (ok) {
      const marke = `[Bild ${b.id}]`;
      this.werte.update((w) =>
        Object.fromEntries(Object.entries(w).map(([k, v]) => [k, v.split(marke).join('')])),
      );
      this.daten.reload();
    }
  }

  protected async herunterladen(r: ReviewDto, format: string): Promise<void> {
    const anonym = !this.meine() && this.anonym() ? '&anonym=true' : '';
    await this.aktion.ausfuehren(null, async () => {
      const blob = await this.dateien.laden(
        this.kontext.kennung(),
        `${this.basis()}/dokument?format=${format}&sprache=${this.sprache}${anonym}`,
      );
      speichern(blob, dateiname(r, format), false);
    });
  }

  protected async gesichert(): Promise<void> {
    await this.aktion.ausfuehren(null, async () => {
      const blob = await this.dateien.laden(this.kontext.kennung(), `${this.basis()}/gesichert`);
      speichern(blob, `AAR_${this.id()}.pdf`, false);
    });
  }
}

/** Liest eine Datei als Data-URL. */
export function dataUrl(datei: Blob): Promise<string> {
  return new Promise((ok, fehler) => {
    const leser = new FileReader();
    leser.onload = () => ok(String(leser.result));
    leser.onerror = () => fehler(leser.error);
    leser.readAsDataURL(datei);
  });
}
