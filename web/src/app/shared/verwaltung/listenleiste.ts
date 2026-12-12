import { ChangeDetectionStrategy, Component, input, model, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';

/** Ab dieser Zahl von Einträgen zeigt die Leiste eine Suche (VW-09). */
export const SUCHE_AB = 8;

/** Leiste oben in einem Bereich der Verwaltung: Titel, «+ Neu …» und bei längeren Listen eine Suche (VW-09). */
@Component({
  selector: 'sw-listenleiste',
  imports: [TranslocoDirective],
  template: `
    <div class="leiste" *transloco="let t">
      <h2>{{ titel() }}</h2>
      @if (anzahl() >= suchenAb) {
        <label>
          <span class="unsichtbar">{{ t('allgemein.suchen') }}</span>
          <input
            type="search"
            [placeholder]="t('allgemein.suchen')"
            [value]="suche()"
            (input)="suche.set($any($event.target).value)"
            data-test="listen-suche"
          />
        </label>
      }
      @if (neuText(); as n) {
        <button type="button" class="haupt" (click)="neu.emit()" [attr.data-test]="test()">
          + {{ n }}
        </button>
      }
    </div>
  `,
  styles: `
    .leiste {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.5rem 1rem;
    }
    h2 {
      margin-inline-end: auto;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Listenleiste {
  readonly titel = input.required<string>();
  /** Text des Knopfs ohne «+»; ohne Text kein Knopf (z. B. ohne Recht). */
  readonly neuText = input<string>();
  readonly anzahl = input(0);
  readonly test = input<string>();
  readonly suche = model('');
  readonly neu = output();
  protected readonly suchenAb = SUCHE_AB;
}

/** Filtert nach Suchtext (ohne Gross-/Kleinschreibung) über die genannten Texte eines Eintrags. */
export function passt(suche: string, ...texte: (string | null | undefined)[]): boolean {
  const s = suche.trim().toLocaleLowerCase();
  return !s || texte.some((x) => (x ?? '').toLocaleLowerCase().includes(s));
}
