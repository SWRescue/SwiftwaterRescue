import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { fehlerSchluessel } from '../../core/fehler';
import { Meldung } from '../meldung/meldung';

/** Fehler beim Laden eines Bereichs, einheitlich mit «Erneut versuchen» (VW-12). */
@Component({
  selector: 'sw-ladefehler',
  imports: [TranslocoDirective, Meldung],
  template: `
    @if (fehler()) {
      <sw-meldung *transloco="let t" data-test="ladefehler">
        {{ t(text()) }}
        <button type="button" (click)="erneut.emit()" data-test="erneut">
          {{ t('allgemein.erneut') }}
        </button>
      </sw-meldung>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Ladefehler {
  readonly fehler = input<unknown>();
  readonly erneut = output();
  protected readonly text = computed(() => fehlerSchluessel(this.fehler()));
}
