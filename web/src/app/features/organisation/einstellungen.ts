import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { einstellungenSpeichern } from '../../core/api/generiert/fn/verwaltung/einstellungen-speichern';
import { SPRACHEN } from '../../core/i18n/sprachen';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from './organisation-kontext';

/** Einstellungen der Organisation: Vorgabesprache (ML-03), Einheit (KO-09), Frist des Applikationslogs (VW-07). */
@Component({
  selector: 'sw-einstellungen',
  imports: [AenderungenMelden, Zahlbereich, TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('einstellungen.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      <sw-karte>
        <form swAenderungen (ngSubmit)="speichern()" data-test="einstellungen">
          <label class="feld">
            {{ t('einstellungen.vorgabesprache') }}
            <select name="sprache" [(ngModel)]="sprache">
              @for (s of sprachen; track s) {
                <option [value]="s">{{ t('sprachen.' + s) }}</option>
              }
            </select>
          </label>
          <label class="feld">
            {{ t('einstellungen.geschwindigkeit') }}
            <select name="geschwindigkeit" [(ngModel)]="geschwindigkeit">
              <option value="ms">{{ t('einheit.ms') }}</option>
              <option value="kmh">{{ t('einheit.kmh') }}</option>
              <option value="beide">{{ t('einheit.beide') }}</option>
            </select>
          </label>
          <label class="feld">
            {{ t('einstellungen.applog_frist') }}
            <input name="frist" type="number" min="1" max="365" [(ngModel)]="frist" />
          </label>
          <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
            {{ t('allgemein.speichern') }}
          </button>
        </form>
      </sw-karte>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Einstellungen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly sprachen = SPRACHEN;
  protected readonly sprache = signal('de');
  protected readonly geschwindigkeit = signal('ms');
  protected readonly frist = signal(30);

  constructor() {
    effect(() => {
      const e = this.kontext.einstellungen.value();
      if (e) {
        this.sprache.set(e.vorgabesprache);
        this.geschwindigkeit.set(e.geschwindigkeit);
        this.frist.set(Number(e.applogFristTage));
      }
    });
  }

  protected async speichern(): Promise<void> {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(einstellungenSpeichern, {
          mandant: this.kontext.kennung(),
          body: {
            vorgabesprache: this.sprache(),
            geschwindigkeit: this.geschwindigkeit(),
            applogFristTage: Number(this.frist()),
          },
        }),
      )
    ) {
      this.kontext.einstellungen.reload();
    }
  }
}
