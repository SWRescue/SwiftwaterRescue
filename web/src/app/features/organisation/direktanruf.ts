import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { direktanrufAbfragen } from '../../core/api/generiert/fn/organisation/direktanruf-abfragen';
import { direktanrufSpeichern } from '../../core/api/generiert/fn/organisation/direktanruf-speichern';
import { DirektanrufDto } from '../../core/api/generiert/models/direktanruf-dto';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { OrganisationKontext } from './organisation-kontext';

/**
 * Einstellung «Direktanruf» (EK-10): Telefonnummern der Teilnehmenden im Einsatz anzeigen, mit
 * Knopf «Anrufen»; wer die Nummer pflegt und wer sie sieht. Je Einsatztyp schaltet die Funktion
 * «Direktanruf» sie zusätzlich ein oder aus.
 */
@Component({
  selector: 'sw-direktanruf',
  imports: [AenderungenMelden, TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('direktanruf.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      <sw-karte>
        <p class="hinweis">{{ t('direktanruf.erklaerung') }}</p>
        <form swAenderungen (ngSubmit)="speichern()" data-test="direktanruf">
          @for (f of felder; track f) {
            <label class="feld zeile">
              <input
                type="checkbox"
                [name]="f"
                [ngModel]="wert()[f]"
                (ngModelChange)="setzen(f, $event)"
                [attr.data-test]="'direktanruf-' + f"
              />
              {{ t('direktanruf.feld.' + f) }}
            </label>
          }
          <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
            {{ t('allgemein.speichern') }}
          </button>
        </form>
      </sw-karte>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Direktanruf {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly felder = ['anzeigen', 'anrufen', 'selbst', 'nurLeitung'] as const;
  protected readonly wert = signal<DirektanrufDto>({
    anzeigen: false,
    anrufen: true,
    selbst: true,
    nurLeitung: false,
  });

  private readonly geladen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(direktanrufAbfragen, { mandant }),
  });

  constructor() {
    effect(() => {
      const w = this.geladen.value();
      if (w) {
        this.wert.set(w);
      }
    });
  }

  protected setzen(feld: keyof DirektanrufDto, an: boolean): void {
    this.wert.update((w) => ({ ...w, [feld]: an }));
  }

  protected async speichern(): Promise<void> {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(direktanrufSpeichern, {
          mandant: this.kontext.kennung(),
          body: this.wert(),
        }),
      )
    ) {
      this.geladen.reload();
    }
  }
}
