import {
  ChangeDetectionStrategy,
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
export const ABSCHNITTE = ['inc', 'people', 'res', 'ext', 'log'];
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

/** After Action Review einrichten (LO-13): Felder, Abschnitte, Kopf und erlaubte Dokumente; Recht aar_cfg. */
@Component({
  selector: 'sw-review-einrichtung',
  imports: [TranslocoDirective, FormsModule, Karte, Meldung],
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
        <form (ngSubmit)="speichern()" data-test="einrichtung-form">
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
            @for (f of e.felder; track $index; let i = $index) {
              <fieldset class="zeile" data-test="feld">
                <select
                  [(ngModel)]="f.art"
                  [name]="'art' + i"
                  [attr.aria-label]="t('review.feldart')"
                >
                  @for (a of feldarten; track a) {
                    <option [value]="a">{{ t('review.art_' + a) }}</option>
                  }
                </select>
                <input
                  [(ngModel)]="f.bezeichnung"
                  [name]="'bez' + i"
                  required
                  maxlength="200"
                  [placeholder]="t('review.bezeichnung')"
                  data-test="bezeichnung"
                />
                <input
                  [(ngModel)]="f.hinweis"
                  [name]="'hin' + i"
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
                    [name]="'opt' + i"
                    [placeholder]="t('review.optionen')"
                    data-test="optionen"
                  ></textarea>
                }
                <span class="knoepfe">
                  <button
                    type="button"
                    (click)="bewegen(i, -1)"
                    [attr.aria-label]="t('review.hoch')"
                  >
                    ↑
                  </button>
                  <button
                    type="button"
                    (click)="bewegen(i, 1)"
                    [attr.aria-label]="t('review.runter')"
                  >
                    ↓
                  </button>
                  <button type="button" (click)="entfernen(i)" data-test="feld-entfernen">
                    {{ t('allgemein.entfernen') }}
                  </button>
                </span>
              </fieldset>
            }
            <button type="button" (click)="hinzufuegen()" data-test="feld-neu">
              {{ t('review.feld_neu') }}
            </button>
            <p class="hinweis">{{ t('review.felder_hinweis') }}</p>
          </sw-karte>
          <button class="haupt" type="submit" [disabled]="aktion.laeuft()" data-test="speichern">
            {{ t('allgemein.speichern') }}
          </button>
        </form>
      }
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
  protected readonly abschnitte = ABSCHNITTE;
  protected readonly zustaende = ZUSTAENDE;
  protected readonly optionen = optionenLesen;

  protected readonly e = signal<RevieweinrichtungDto | null>(null);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(revieweinrichtungAbfragen, { mandant }),
  });

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.e.set({
          ...d,
          felder: d.felder.map((f) => ({ ...f, optionen: f.optionen ? [...f.optionen] : null })),
          abschnitte: [...d.abschnitte],
          downloads: [...d.downloads],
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

  protected hinzufuegen(): void {
    const neu: ReviewfeldDto = {
      id: null,
      art: 'text',
      bezeichnung: '',
      hinweis: null,
      optionen: null,
    };
    this.aendern((e) => ({ ...e, felder: [...e.felder, neu] }));
  }

  protected bewegen(i: number, richtung: -1 | 1): void {
    this.aendern((e) => ({ ...e, felder: verschieben(e.felder, i, richtung) }));
  }

  protected entfernen(i: number): void {
    this.aendern((e) => ({ ...e, felder: e.felder.filter((_, j) => j !== i) }));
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
    const body = {
      ...e,
      felder: e.felder.map((f) => ({
        ...f,
        optionen: f.art === 'select' ? (f.optionen ?? []) : null,
      })),
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(revieweinrichtungSpeichern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
    }
  }
}
