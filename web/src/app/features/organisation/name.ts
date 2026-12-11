import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { OrganisationKontext, farbe } from './organisation-kontext';

/** Name einer Person mit den Farbpunkten ihrer Einsatzgruppen (EI-24). */
@Component({
  selector: 'sw-name',
  template: `<span translate="no">{{ name() ?? kontext.namen().get(kontoId()) ?? '–' }}</span>
    @for (gruppe of gruppen(); track gruppe.id) {
      <span class="punkt" [style.background]="farbe(gruppe.farbe)" [title]="gruppe.name"></span>
    }`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Name {
  protected readonly kontext = inject(OrganisationKontext);
  readonly kontoId = input.required<string>();
  /** Angezeigter Name; ohne Angabe der Name aus der Personenliste. */
  readonly name = input<string | null>(null);
  protected readonly gruppen = computed(() => this.kontext.punkte().get(this.kontoId()) ?? []);
  protected readonly farbe = farbe;
}
