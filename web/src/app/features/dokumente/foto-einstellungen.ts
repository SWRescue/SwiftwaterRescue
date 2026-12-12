import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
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
import { fotoeinstellungenAbfragen } from '../../core/api/generiert/fn/dokumente/fotoeinstellungen-abfragen';
import { fotoeinstellungenAendern } from '../../core/api/generiert/fn/dokumente/fotoeinstellungen-aendern';
import { FotoeinstellungenDto } from '../../core/api/generiert/models/fotoeinstellungen-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Verwaltung «Fotos» mit dem Recht «Funktionen einstellen»: Speicher je Einsatz, Bildgrösse und Qualität (FO-02). */
@Component({
  selector: 'sw-foto-einstellungen',
  imports: [AenderungenMelden, Zahlbereich, TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('fotoeinstellungen.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (wert(); as w) {
        <sw-karte [titel]="t('fotoeinstellungen.titel')">
          <form swAenderungen (ngSubmit)="speichern(w)" data-test="foto-einstellungen">
            <label class="feld">
              {{ t('fotoeinstellungen.speicher_mb') }}
              <input
                name="speicher"
                type="number"
                min="10"
                max="10000"
                [(ngModel)]="w.speicherMb"
              />
            </label>
            <label class="feld">
              {{ t('fotoeinstellungen.kante') }}
              <input name="kante" type="number" min="640" max="4096" [(ngModel)]="w.kante" />
            </label>
            <label class="feld">
              {{ t('fotoeinstellungen.qualitaet') }}
              <input name="qualitaet" type="number" min="40" max="95" [(ngModel)]="w.qualitaet" />
            </label>
            <p class="hinweis">{{ t('fotoeinstellungen.hinweis') }}</p>
            <div class="knoepfe">
              <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FotoEinstellungen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly wert = signal<FotoeinstellungenDto | null>(null);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(fotoeinstellungenAbfragen, { mandant }),
  });

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) this.wert.set({ ...d });
    });
  }

  protected async speichern(w: FotoeinstellungenDto): Promise<void> {
    const body: FotoeinstellungenDto = {
      speicherMb: Number(w.speicherMb),
      kante: Number(w.kante),
      qualitaet: Number(w.qualitaet),
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(fotoeinstellungenAendern, { mandant: this.kontext.kennung(), body }),
      )
    ) {
      this.daten.reload();
    }
  }
}
