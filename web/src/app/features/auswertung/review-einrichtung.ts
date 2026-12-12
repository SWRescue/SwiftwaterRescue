import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import { NgTemplateOutlet } from '@angular/common';
import {
  ChangeDetectionStrategy,
  computed,
  Component,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { revieweinrichtungAbfragen } from '../../core/api/generiert/fn/review/revieweinrichtung-abfragen';
import { revieweinrichtungSpeichern } from '../../core/api/generiert/fn/review/revieweinrichtung-speichern';
import { einsatzkonfigurationAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatzkonfiguration-abfragen';
import { FeedbackeinrichtungDto } from '../../core/api/generiert/models/feedbackeinrichtung-dto';
import { RevieweinrichtungDto } from '../../core/api/generiert/models/revieweinrichtung-dto';
import { ReviewfeldDto } from '../../core/api/generiert/models/reviewfeld-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { dataUrl } from './review';

export const FELDARTEN = [
  'head',
  'text',
  'area',
  'date',
  'time',
  'number',
  'select',
  'check',
  'img',
];
export const ABSCHNITTE = ['inc', 'people', 'res', 'ext', 'wt', 'st', 'chk', 'fb', 'log'];
/** Fragearten des Einsatzfeedbacks: wie im Review, ohne Bilder (LO-18). */
export const FEEDBACKARTEN = FELDARTEN.filter((a) => a !== 'img');

/** Leere Feedback-Einrichtung, falls der Server keine liefert. */
export function feedbackLeer(): FeedbackeinrichtungDto {
  return { an: false, einleitung: '', tage: 7, anonym: false, typen: [], felder: [] };
}
export const ZUSTAENDE = ['wip', 'rel', 'nr'];

/** Verschiebt ein Element um eine Stelle; ausserhalb der Liste bleibt sie gleich. */
export function verschieben<T>(liste: readonly T[], i: number, richtung: -1 | 1): T[] {
  const j = i + richtung;
  if (j < 0 || j >= liste.length) {
    return [...liste];
  }
  const neu = [...liste];
  [neu[i], neu[j]] = [neu[j], neu[i]];
  return neu;
}

/** Werte einer Auswahl: eine Zeile je Wert. */
export function optionenLesen(text: string): string[] {
  return [
    ...new Set(
      text
        .split('\n')
        .map((o) => o.trim())
        .filter((o) => o),
    ),
  ];
}

type Liste = 'felder' | 'feedback';

/** After Action Review einrichten (LO-13): Felder, Abschnitte, Kopf und erlaubte Dokumente; Recht aar_cfg. */
@Component({
  selector: 'sw-review-einrichtung',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    NgTemplateOutlet,
    Karte,
    Meldung,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('review.einrichtung') }}</h2>
      <p class="hinweis">{{ t('review.einrichtung_hinweis') }}</p>
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (e(); as e) {
        <form swAenderungen (ngSubmit)="speichern()" data-test="einrichtung-form">
          <sw-karte>
            <h3>{{ t('review.kopf') }}</h3>
            <label class="feld">
              {{ t('review.titel_dokument') }}
              <input
                [(ngModel)]="e.titel"
                name="titel"
                required
                maxlength="200"
                data-test="titel"
              />
            </label>
            <label class="feld">
              {{ t('review.organisation') }}
              <input [(ngModel)]="e.organisation" name="organisation" maxlength="200" />
            </label>
            <div class="feld">
              {{ t('review.logo') }}
              @if (e.logo; as l) {
                <img class="logo" [src]="logoOk(l)" alt="" />
                <button type="button" (click)="e.logo = null" data-test="logo-entfernen">
                  {{ t('allgemein.entfernen') }}
                </button>
              }
              <input
                type="file"
                accept="image/png,image/jpeg"
                (change)="logo($event)"
                data-test="logo"
              />
            </div>
          </sw-karte>

          <sw-karte>
            <h3>{{ t('review.abschnitte') }}</h3>
            @for (a of abschnitte; track a) {
              <label>
                <input
                  type="checkbox"
                  [checked]="e.abschnitte.includes(a)"
                  (change)="umschalten('abschnitte', a, $any($event.target).checked)"
                  [attr.data-test]="'abschnitt-' + a"
                />
                {{ t('review.abschnitt_' + a) }}
              </label>
            }
            <h3>{{ t('review.downloads') }}</h3>
            <p class="hinweis">{{ t('review.downloads_hinweis') }}</p>
            <table class="liste">
              <thead>
                <tr>
                  <th></th>
                  @for (z of zustaende; track z) {
                    <th>{{ t('review.status_' + z) }}</th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (f of ['docx', 'pdf']; track f) {
                  <tr>
                    <td>{{ t('review.format_' + f) }}</td>
                    @for (z of zustaende; track z) {
                      <td>
                        <input
                          type="checkbox"
                          [checked]="e.downloads.includes(f + ':' + z)"
                          (change)="
                            umschalten('downloads', f + ':' + z, $any($event.target).checked)
                          "
                          [attr.data-test]="'download-' + f + '-' + z"
                        />
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </sw-karte>

          <sw-karte>
            <h3>{{ t('review.felder') }}</h3>
            <ng-container
              *ngTemplateOutlet="
                editor;
                context: { $implicit: e.felder, liste: 'felder', arten: feldarten }
              "
            ></ng-container>
            <p class="hinweis">{{ t('review.felder_hinweis') }}</p>
          </sw-karte>

          <sw-karte data-test="feedback-einrichtung">
            @if (fb(); as fb) {
              <h3>{{ t('review.feedback') }}</h3>
              <p class="hinweis">{{ t('review.feedback_einrichtung_hinweis') }}</p>
              <label>
                <input
                  type="checkbox"
                  [ngModel]="fb.an"
                  (ngModelChange)="fbSetzen({ an: $event })"
                  name="fbAn"
                  data-test="fb-an"
                />
                {{ t('review.feedback_an') }}
              </label>
              <label>
                <input
                  type="checkbox"
                  [ngModel]="fb.anonym"
                  (ngModelChange)="fbSetzen({ anonym: $event })"
                  name="fbAnonym"
                  data-test="fb-anonym"
                />
                {{ t('review.feedback_anonym') }}
              </label>
              <label class="feld">
                {{ t('review.feedback_tage') }}
                <input
                  type="number"
                  min="1"
                  max="90"
                  [ngModel]="fb.tage"
                  (ngModelChange)="fbSetzen({ tage: $event })"
                  name="fbTage"
                  data-test="fb-tage"
                />
              </label>
              <label class="feld">
                {{ t('review.feedback_einleitung') }}
                <textarea
                  rows="3"
                  maxlength="1000"
                  [ngModel]="fb.einleitung"
                  (ngModelChange)="fbSetzen({ einleitung: $event })"
                  name="fbEinleitung"
                  data-test="fb-einleitung"
                ></textarea>
              </label>
              @if (typen().length) {
                <fieldset>
                  <legend>{{ t('review.feedback_typen') }}</legend>
                  @for (ty of typen(); track ty.id) {
                    <label>
                      <input
                        type="checkbox"
                        [checked]="fb.typen.includes(ty.id)"
                        (change)="typUmschalten(ty.id, $any($event.target).checked)"
                        [attr.data-test]="'fb-typ-' + ty.id"
                      />
                      <span translate="no">{{ ty.name }}</span>
                    </label>
                  }
                </fieldset>
              }
              <h4>{{ t('review.feedback_fragen') }}</h4>
              <ng-container
                *ngTemplateOutlet="
                  editor;
                  context: { $implicit: fb.felder, liste: 'feedback', arten: feedbackarten }
                "
              ></ng-container>
            }
          </sw-karte>
          <button class="haupt" type="submit" [disabled]="aktion.laeuft()" data-test="speichern">
            {{ t('allgemein.speichern') }}
          </button>
        </form>
      }
      <ng-template #editor let-felder let-liste="liste" let-arten="arten">
        @for (f of felder; track $index; let i = $index) {
          <fieldset class="zeile" [attr.data-test]="liste === 'felder' ? 'feld' : 'fb-feld'">
            <select
              [(ngModel)]="f.art"
              [name]="liste + 'art' + i"
              [attr.aria-label]="t('review.feldart')"
            >
              @for (a of arten; track a) {
                <option [value]="a">{{ t('review.art_' + a) }}</option>
              }
            </select>
            <input
              [(ngModel)]="f.bezeichnung"
              [name]="liste + 'bez' + i"
              required
              maxlength="200"
              [placeholder]="t('review.bezeichnung')"
              data-test="bezeichnung"
            />
            <input
              [(ngModel)]="f.hinweis"
              [name]="liste + 'hin' + i"
              maxlength="500"
              [placeholder]="t('review.hinweis_feld')"
            />
            @if (f.art === 'select') {
              <textarea
                rows="3"
                [ngModel]="
                  (f.optionen ?? []).join(
                    '
'
                  )
                "
                (ngModelChange)="f.optionen = optionen($event)"
                [name]="liste + 'opt' + i"
                [placeholder]="t('review.optionen')"
                data-test="optionen"
              ></textarea>
            }
            <span class="knoepfe">
              <button
                type="button"
                (click)="bewegen(liste, i, -1)"
                [attr.aria-label]="t('review.hoch')"
              >
                ↑
              </button>
              <button
                type="button"
                (click)="bewegen(liste, i, 1)"
                [attr.aria-label]="t('review.runter')"
              >
                ↓
              </button>
              <button type="button" (click)="entfernen(liste, i)" data-test="feld-entfernen">
                {{ t('allgemein.entfernen') }}
              </button>
            </span>
          </fieldset>
        }
        <button
          type="button"
          (click)="hinzufuegen(liste)"
          [attr.data-test]="liste === 'felder' ? 'feld-neu' : 'fb-feld-neu'"
        >
          {{ t('review.feld_neu') }}
        </button>
      </ng-template>
    </section>
  `,
  styles: `
    .feld {
      display: flex;
      flex-direction: column;
      gap: 0.2rem;
      margin-bottom: 0.6rem;
      align-items: flex-start;
    }
    .logo {
      max-height: 4rem;
      background: #fff;
    }
    .zeile {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
      margin-bottom: 0.5rem;
    }
    .knoepfe {
      display: flex;
      gap: 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewEinrichtung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly feldarten = FELDARTEN;
  protected readonly feedbackarten = FEEDBACKARTEN;
  protected readonly abschnitte = ABSCHNITTE;
  protected readonly zustaende = ZUSTAENDE;
  protected readonly optionen = optionenLesen;

  protected readonly e = signal<RevieweinrichtungDto | null>(null);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(revieweinrichtungAbfragen, { mandant }),
  });

  /** Einsatztypen für das automatische Feedback; ohne Leserecht bleibt die Liste leer. */
  private readonly konfiguration = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(einsatzkonfigurationAbfragen, { mandant }),
  });
  protected readonly typen = computed(() =>
    ((this.konfiguration.hasValue() ? this.konfiguration.value()?.einsatztypen : null) ?? []).map(
      (t) => ({ id: t.id, name: t.name }),
    ),
  );
  protected readonly fb = computed(() => this.e()?.feedback ?? null);

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.e.set({
          ...d,
          felder: d.felder.map((f) => ({ ...f, optionen: f.optionen ? [...f.optionen] : null })),
          abschnitte: [...d.abschnitte],
          downloads: [...d.downloads],
          feedback: {
            ...(d.feedback ?? feedbackLeer()),
            typen: [...(d.feedback?.typen ?? [])],
            felder: (d.feedback?.felder ?? []).map((f) => ({
              ...f,
              optionen: f.optionen ? [...f.optionen] : null,
            })),
          },
        });
      }
    });
  }

  protected logoOk(l: string): string {
    return /^data:image\/(png|jpeg);base64,/.test(l) ? l : '';
  }

  private aendern(f: (e: RevieweinrichtungDto) => RevieweinrichtungDto): void {
    const e = this.e();
    if (e) {
      this.e.set(f(e));
    }
  }

  protected umschalten(liste: 'abschnitte' | 'downloads', wert: string, an: boolean): void {
    this.aendern((e) => ({
      ...e,
      [liste]: an ? [...new Set([...e[liste], wert])] : e[liste].filter((x) => x !== wert),
    }));
  }

  /** Ändert die Felder des Reviews oder die Fragen des Feedbacks. */
  private felderAendern(liste: Liste, f: (felder: ReviewfeldDto[]) => ReviewfeldDto[]): void {
    this.aendern((e) =>
      liste === 'felder'
        ? { ...e, felder: f(e.felder) }
        : {
            ...e,
            feedback: { ...(e.feedback ?? feedbackLeer()), felder: f(e.feedback?.felder ?? []) },
          },
    );
  }

  protected hinzufuegen(liste: Liste): void {
    const neu: ReviewfeldDto = {
      id: null,
      art: 'text',
      bezeichnung: '',
      hinweis: null,
      optionen: null,
    };
    this.felderAendern(liste, (felder) => [...felder, neu]);
  }

  protected bewegen(liste: Liste, i: number, richtung: -1 | 1): void {
    this.felderAendern(liste, (felder) => verschieben(felder, i, richtung));
  }

  protected entfernen(liste: Liste, i: number): void {
    this.felderAendern(liste, (felder) => felder.filter((_, j) => j !== i));
  }

  protected fbSetzen(teil: Partial<FeedbackeinrichtungDto>): void {
    this.aendern((e) => ({ ...e, feedback: { ...(e.feedback ?? feedbackLeer()), ...teil } }));
  }

  protected typUmschalten(id: string, an: boolean): void {
    this.aendern((e) => {
      const fb = e.feedback ?? feedbackLeer();
      return {
        ...e,
        feedback: {
          ...fb,
          typen: an ? [...new Set([...fb.typen, id])] : fb.typen.filter((x) => x !== id),
        },
      };
    });
  }

  protected async logo(ev: Event): Promise<void> {
    const feld = ev.target as HTMLInputElement;
    const datei = feld.files?.[0];
    feld.value = '';
    if (!datei) {
      return;
    }
    if (datei.size > 1_500_000) {
      this.aktion.meldung.set({ text: 'fehler.review.logo_ungueltig', fehler: true });
      return;
    }
    const url = await dataUrl(datei);
    this.aendern((e) => ({ ...e, logo: url }));
  }

  protected async speichern(): Promise<void> {
    const e = this.e();
    if (!e) {
      return;
    }
    const bereinigen = (felder: ReviewfeldDto[]) =>
      felder.map((f) => ({ ...f, optionen: f.art === 'select' ? (f.optionen ?? []) : null }));
    const body: RevieweinrichtungDto = {
      ...e,
      felder: bereinigen(e.felder),
      feedback: e.feedback
        ? {
            ...e.feedback,
            tage: Number(e.feedback.tage) || 7,
            felder: bereinigen(e.feedback.felder),
          }
        : null,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(revieweinrichtungSpeichern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
    }
  }
}
