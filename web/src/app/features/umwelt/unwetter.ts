import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { EinsatzUnwetterDto } from '../../core/api/generiert/models/einsatz-unwetter-dto';
import { UnwettertextDto } from '../../core/api/generiert/models/unwettertext-dto';
import { UnwetterwarnungDto } from '../../core/api/generiert/models/unwetterwarnung-dto';

/** Gefahrentypen von MeteoAlarm in der Reihenfolge der Verwaltung (UW-02). */
export const UNWETTER_TYPEN = [
  'gewitter',
  'regen',
  'hochwasser',
  'regen_hochwasser',
  'wind',
  'schnee',
  'nebel',
  'hitze',
  'kaelte',
  'waldbrand',
  'lawinen',
] as const;

/** Farbe der Gefahrenstufe wie bei MeteoSchweiz (UW-01). */
export function unwetterFarbe(stufe: number): string {
  return stufe >= 5 ? '#8b0057' : stufe === 4 ? '#e3001b' : stufe === 3 ? '#ff8c00' : '#f2c200';
}

/** Texte in der Sprache der Oberfläche, sonst Deutsch, sonst die erste vorhandene (UW-01). */
export function unwetterText(
  w: Pick<UnwetterwarnungDto, 'texte'>,
  sprache: string,
): UnwettertextDto | null {
  return (
    w.texte.find((t) => t.sprache === sprache) ??
    w.texte.find((t) => t.sprache === 'de') ??
    w.texte[0] ??
    null
  );
}

/** Künftige Warnung: beginnt erst später (auf der Karte gestrichelt). */
export function unwetterKuenftig(
  w: Pick<UnwetterwarnungDto, 'beginn'>,
  jetzt = Date.now(),
): boolean {
  return !!w.beginn && Date.parse(w.beginn) > jetzt;
}

/** Eine Warnung mit Stufe, Gültigkeit, Gebiet und den Texten von MeteoSchweiz. */
@Component({
  selector: 'sw-unwetterwarnung',
  imports: [TranslocoDirective, DatePipe],
  template: `
    <ng-container *transloco="let t">
      @let w = warnung();
      @let tx = text();
      <h3>
        <span class="stufe" [style.background]="farbe()">{{ w.stufe }}</span>
        <span translate="no">{{ tx?.ereignis || t('unwetter.typ.' + w.typ) }}</span>
      </h3>
      <p>
        {{ t('unwetter.stufe.' + w.stufe) }}
        @if (w.beginn) {
          · {{ t('unwetter.ab', { zeit: (w.beginn | date: 'short') }) }}
        }
        @if (w.ende) {
          · {{ t('unwetter.bis', { zeit: (w.ende | date: 'short') }) }}
        }
      </p>
      @if (w.gebiet) {
        <p>
          {{ t('unwetter.gebiet') }}: <span translate="no">{{ w.gebiet }}</span>
        </p>
      }
      @if (w.pls || w.kraefte) {
        <p data-test="unwetter-betrifft">
          {{ t(w.pls ? 'unwetter.betrifft_pls' : 'unwetter.betrifft_kraefte') }}
        </p>
      }
      @if (tx) {
        @if (tx.titel) {
          <p translate="no">
            <b>{{ tx.titel }}</b>
          </p>
        }
        @if (tx.beschreibung) {
          <p translate="no">{{ tx.beschreibung }}</p>
        }
        @if (tx.anweisung) {
          <p translate="no">{{ tx.anweisung }}</p>
        }
      }
      <p class="hinweis">{{ t('unwetter.quelle') }}</p>
    </ng-container>
  `,
  styles: `
    .stufe {
      display: inline-block;
      min-width: 1.5em;
      margin-inline-end: 0.4em;
      border-radius: 4px;
      color: #000;
      text-align: center;
    }
    p {
      white-space: pre-line;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Unwetterwarnung {
  private readonly transloco = inject(TranslocoService);
  readonly warnung = input.required<UnwetterwarnungDto>();
  protected readonly text = computed(() =>
    unwetterText(this.warnung(), this.transloco.getActiveLang()),
  );
  protected readonly farbe = computed(() => unwetterFarbe(Number(this.warnung().stufe)));
}

/** Betroffene Warnungen eines Einsatzes (UW-04) mit Stand der Quelle (UW-03). */
@Component({
  selector: 'sw-unwetter',
  imports: [TranslocoDirective, DatePipe, Unwetterwarnung],
  template: `
    <ng-container *transloco="let t">
      @if (daten(); as d) {
        @if (!d.erreichbar) {
          <p class="hinweis" data-test="unwetter-fehler">{{ t('unwetter.nicht_erreichbar') }}</p>
        }
        @for (w of d.betroffen; track w.id) {
          <sw-unwetterwarnung [warnung]="w" data-test="unwetter-warnung" />
        } @empty {
          <p>{{ t('unwetter.keine') }}</p>
        }
        @if (d.abgerufen) {
          <p class="hinweis">
            {{ t('unwetter.abgerufen', { zeit: (d.abgerufen | date: 'shortTime') }) }}
          </p>
        }
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </ng-container>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Unwetter {
  readonly daten = input<EinsatzUnwetterDto | null>(null);
}
