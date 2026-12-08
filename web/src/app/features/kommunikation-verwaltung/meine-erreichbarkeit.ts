import { ChangeDetectionStrategy, Component, inject, resource } from '@angular/core';
import { DatePipe } from '@angular/common';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meineErreichbarkeit } from '../../core/api/generiert/fn/kommunikation/meine-erreichbarkeit';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/**
 * Hinweis an die Person, wenn ihre Apps nicht oder nur eingeschränkt erreichbar sind, ruhiger Hinweis ohne App,
 * und der nächste Probealarm (ER-07).
 */
@Component({
  selector: 'sw-meine-erreichbarkeit',
  imports: [TranslocoDirective, DatePipe, Meldung],
  template: `
    @if (daten.value(); as d) {
      <ng-container *transloco="let t">
        @if (d.stufe === 'keine') {
          <sw-meldung art="hinweis" data-test="meine-erreichbarkeit">{{
            t('erreichbarkeit.meine_keine')
          }}</sw-meldung>
        } @else if (d.stufe !== 'gruen') {
          <sw-meldung
            [art]="d.stufe === 'rot' ? 'fehler' : 'hinweis'"
            data-test="meine-erreichbarkeit"
          >
            {{ t('erreichbarkeit.meine_' + d.stufe) }}
            @for (g of d.geraete; track g.geraet) {
              @if (g.gruende.length) {
                <br /><span translate="no">{{ g.modell || g.plattform }}</span
                >:
                @for (r of g.gruende; track r; let letzter = $last) {
                  {{ t('erreichbarkeit.grund.' + r) }}{{ letzter ? '' : ', ' }}
                }
              }
            }
          </sw-meldung>
        }
        @if (d.naechsterProbealarm) {
          <p class="hinweis" data-test="mein-probealarm">
            {{
              t('erreichbarkeit.naechster', { zeit: (d.naechsterProbealarm | date: 'EEEE, short') })
            }}
          </p>
        }
      </ng-container>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeineErreichbarkeit {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineErreichbarkeit, { mandant }),
  });
}
