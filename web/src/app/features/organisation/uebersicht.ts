import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { OrganisationKontext } from './organisation-kontext';
import { Karte } from '../../shared/karte/karte';
import { MeineAngaben } from './meine-angaben';
import { MeineSicherheit } from '../sicherheit/meine-sicherheit';
import { MeineErreichbarkeit } from '../kommunikation-verwaltung/meine-erreichbarkeit';
import { MeineChecklisten } from '../checklisten/meine-checklisten';
import { Uebungsplan } from '../planungen/uebungsplan';
import { MeinAssistent } from '../assistent/mein-assistent';

/** Eigene Angaben (Verfügbarkeit, Gruppen, Ausbildung) und Rechte in der Organisation. */
@Component({
  selector: 'sw-organisation-uebersicht',
  imports: [
    TranslocoDirective,
    Karte,
    MeineAngaben,
    MeineSicherheit,
    MeineErreichbarkeit,
    MeineChecklisten,
    Uebungsplan,
    MeinAssistent,
  ],
  template: `
    <sw-uebungsplan />
    <sw-meine-checklisten />
    <sw-meine-erreichbarkeit />
    <sw-meine-angaben />
    <sw-meine-sicherheit />
    <sw-mein-assistent />
    <sw-karte *transloco="let t" [titel]="t('organisation.meine_rechte')">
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
    </sw-karte>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrganisationUebersicht {
  protected readonly kontext = inject(OrganisationKontext);
}
