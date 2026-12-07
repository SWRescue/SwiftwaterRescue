import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { SPRACHEN, SprachCode, istSprache, speichereSprache } from '../../core/i18n/sprachen';

/** Auswahl der Sprache der Oberfläche; die Wahl bleibt im Browser gespeichert. */
@Component({
  selector: 'sw-sprachwahl',
  imports: [TranslocoDirective],
  template: `
    <label *transloco="let t" class="sprachwahl">
      <span class="unsichtbar">{{ t('allgemein.sprache') }}</span>
      <select (change)="waehlen($any($event.target).value)">
        @for (sprache of sprachen; track sprache) {
          <option [value]="sprache" [selected]="sprache === aktiv()">
            {{ t('sprachen.' + sprache) }}
          </option>
        }
      </select>
    </label>
  `,
  styleUrl: './sprachwahl.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Sprachwahl {
  private readonly transloco = inject(TranslocoService);

  protected readonly sprachen = SPRACHEN;
  protected readonly aktiv = toSignal(this.transloco.langChanges$, {
    initialValue: this.transloco.getActiveLang(),
  });

  protected waehlen(wert: string): void {
    if (!istSprache(wert)) {
      return;
    }
    this.transloco.setActiveLang(wert satisfies SprachCode);
    speichereSprache(wert);
  }
}
