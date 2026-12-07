import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { OrganisationKontext } from './organisation-kontext';

/** Eigene Rechte in der Organisation. */
@Component({
  selector: 'sw-organisation-uebersicht',
  imports: [TranslocoDirective],
  template: `
    <section *transloco="let t" class="karte">
      <h2>{{ t('organisation.meine_rechte') }}</h2>
      @if (kontext.meineRechte.value(); as meine) {
        @if (meine.istSystemadministrator) {
          <p data-test="systemadministrator">{{ t('organisation.systemadministrator') }}</p>
        }
        <ul>
          @for (recht of meine.rechte; track recht) {
            <li>{{ t('recht.' + recht + '.name') }}</li>
          } @empty {
            <li class="hinweis">{{ t('organisation.keine_rechte') }}</li>
          }
        </ul>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganisationUebersicht {
  protected readonly kontext = inject(OrganisationKontext);
}
