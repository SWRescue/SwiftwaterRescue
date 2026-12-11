import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { FeedbackantwortDto } from '../../core/api/generiert/models/feedbackantwort-dto';
import { ReviewfeldDto } from '../../core/api/generiert/models/reviewfeld-dto';

/** Anzahl je Wert einer Auswahl oder eines Häkchens über alle Antworten (Übersicht im AAR, LO-19). */
export function auszaehlen(
  felder: readonly ReviewfeldDto[],
  antworten: readonly Pick<FeedbackantwortDto, 'werte'>[],
): { feld: ReviewfeldDto; werte: { wert: string; anzahl: number }[] }[] {
  return felder
    .filter((f) => f.art === 'select' || f.art === 'check')
    .map((f) => {
      const id = f.id ?? '';
      const moeglich = f.art === 'check' ? ['1'] : (f.optionen ?? []);
      return {
        feld: f,
        werte: moeglich.map((wert) => ({
          wert,
          anzahl: antworten.filter((a) => a.werte[id] === wert).length,
        })),
      };
    });
}

/** Fragen des Einsatzfeedbacks als Formular oder lesend (LO-17). */
@Component({
  selector: 'sw-feedback-felder',
  imports: [TranslocoDirective, FormsModule],
  template: `
    <ng-container *transloco="let t">
      @for (f of felder(); track f.id) {
        @if (f.art === 'head') {
          <h4>{{ f.bezeichnung }}</h4>
        } @else {
          <div class="feld" [attr.data-test]="'fb-' + f.id">
            <label [for]="praefix() + f.id">{{ f.bezeichnung }}</label>
            @if (f.hinweis) {
              <small class="hinweis">{{ f.hinweis }}</small>
            }
            @if (lesend()) {
              <span class="wert" translate="no">{{ anzeige(f, t) }}</span>
            } @else {
              @switch (f.art) {
                @case ('area') {
                  <textarea
                    [id]="praefix() + f.id"
                    rows="4"
                    [ngModel]="wert(f)"
                    (ngModelChange)="setzen(f, $event)"
                    [name]="praefix() + f.id"
                  ></textarea>
                }
                @case ('select') {
                  <select
                    [id]="praefix() + f.id"
                    [ngModel]="wert(f)"
                    (ngModelChange)="setzen(f, $event)"
                    [name]="praefix() + f.id"
                  >
                    <option value=""></option>
                    @for (o of f.optionen ?? []; track o) {
                      <option [value]="o">{{ o }}</option>
                    }
                  </select>
                }
                @case ('check') {
                  <input
                    [id]="praefix() + f.id"
                    type="checkbox"
                    [checked]="wert(f) === '1'"
                    (change)="setzen(f, $any($event.target).checked ? '1' : '')"
                  />
                }
                @default {
                  <input
                    [id]="praefix() + f.id"
                    [type]="
                      f.art === 'date' || f.art === 'time' || f.art === 'number' ? f.art : 'text'
                    "
                    [step]="f.art === 'number' ? 'any' : null"
                    [ngModel]="wert(f)"
                    (ngModelChange)="setzen(f, $event)"
                    [name]="praefix() + f.id"
                  />
                }
              }
            }
          </div>
        }
      }
    </ng-container>
  `,
  styles: `
    .feld {
      display: flex;
      flex-direction: column;
      gap: 0.2rem;
      margin-bottom: 0.7rem;
    }
    .wert {
      white-space: pre-wrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FeedbackFelder {
  readonly felder = input.required<readonly ReviewfeldDto[]>();
  readonly werte = model<Record<string, string>>({});
  readonly lesend = input(false);
  /** Präfix der Element-IDs, damit mehrere Formulare auf einer Seite eindeutig bleiben. */
  readonly praefix = input('fb-');

  protected wert(f: ReviewfeldDto): string {
    return this.werte()[f.id ?? ''] ?? '';
  }

  protected anzeige(f: ReviewfeldDto, t: (k: string) => string): string {
    const w = this.wert(f);
    if (f.art === 'check') {
      return t(w === '1' ? 'review.ja' : 'review.nein');
    }
    return w || '–';
  }

  protected setzen(f: ReviewfeldDto, wert: unknown): void {
    this.werte.update((w) => ({ ...w, [f.id ?? '']: String(wert ?? '') }));
  }
}
