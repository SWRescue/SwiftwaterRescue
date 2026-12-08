import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { ZielgruppeDto } from '../../core/api/generiert/models/zielgruppe-dto';
import { umschalten } from '../lage-verwaltung/lage-einstellungen';

/** Auswahl zum Namen. */
export interface Wahl {
  id: string;
  name: string;
}

/** Wählt, wer einen Kanal hört bzw. darin spricht (FK-02). */
@Component({
  selector: 'sw-zielgruppe',
  imports: [TranslocoDirective],
  template: `
    <fieldset *transloco="let t">
      <legend>{{ titel() }}</legend>
      <label class="zeile">
        <input type="checkbox" [checked]="wert().alle" (change)="setzen({ alle: !wert().alle })" />
        {{ t('funkverwaltung.alle') }}
      </label>
      <label class="zeile">
        <input
          type="checkbox"
          [checked]="wert().leitung"
          (change)="setzen({ leitung: !wert().leitung })"
        />
        {{ t('funkverwaltung.leitung') }}
      </label>
      @if (!wert().alle) {
        @for (r of rollen(); track r.id) {
          <label class="zeile">
            <input
              type="checkbox"
              [checked]="wert().rollen.includes(r.id)"
              (change)="
                setzen({ rollen: umschalten(wert().rollen, r.id, !wert().rollen.includes(r.id)) })
              "
            />
            <span translate="no">{{ r.name }}</span>
          </label>
        }
        @for (o of optionen(); track o.id) {
          <label class="zeile">
            <input
              type="checkbox"
              [checked]="wert().optionen.includes(o.id)"
              (change)="
                setzen({
                  optionen: umschalten(wert().optionen, o.id, !wert().optionen.includes(o.id)),
                })
              "
            />
            <span translate="no">{{ o.name }}</span>
          </label>
        }
      }
    </fieldset>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Zielgruppe {
  readonly titel = input.required<string>();
  readonly rollen = input<Wahl[]>([]);
  readonly optionen = input<Wahl[]>([]);
  readonly wert = model.required<ZielgruppeDto>();
  protected readonly umschalten = umschalten;

  protected setzen(teil: Partial<ZielgruppeDto>): void {
    this.wert.set({ ...this.wert(), ...teil });
  }
}
