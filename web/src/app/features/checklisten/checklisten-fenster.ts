import { ChangeDetectionStrategy, Component, inject, input, resource } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { einsatzChecklistenAbfragen } from '../../core/api/generiert/fn/checklisten/einsatz-checklisten-abfragen';
import { fehlerSchluessel } from '../../core/fehler';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { ChecklistenAusfuellen } from './checklisten-ausfuellen';

/** Seitenfenster «Checklisten» in der Lagekarte: die Listen der eigenen Rolle für diesen Einsatz (CL-02). */
@Component({
  selector: 'sw-checklisten-fenster',
  imports: [TranslocoDirective, Meldung, ChecklistenAusfuellen],
  template: `
    <div *transloco="let t">
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (daten.value(); as d) {
        <sw-checklisten-ausfuellen
          [einsatzId]="einsatzId()"
          [listen]="d.listen"
          (geaendert)="daten.reload()"
        />
      } @else if (!daten.error()) {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChecklistenFenster {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly fehler = fehlerSchluessel;
  readonly einsatzId = input.required<string>();

  protected readonly daten = resource({
    params: () => ({ mandant: this.kontext.kennung(), einsatzId: this.einsatzId() }),
    loader: ({ params }) => this.api.invoke(einsatzChecklistenAbfragen, params),
  });
}
