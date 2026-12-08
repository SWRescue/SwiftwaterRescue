import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { aufzeichnungLoeschen } from '../../core/api/generiert/fn/einsatz/aufzeichnung-loeschen';
import { aufzeichnungenAbfragen } from '../../core/api/generiert/fn/einsatz/aufzeichnungen-abfragen';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { farbeOk } from '../lage/grundkarte';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Einsätze mit Aufzeichnung (AR-04) und Löschen der Aufzeichnung (AR-05). */
@Component({
  selector: 'sw-aufzeichnungen',
  imports: [TranslocoDirective, DatePipe, RouterLink, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('aufzeichnung.verwaltung') }}</h2>
      <p class="hinweis">{{ t('aufzeichnung.verwaltung_hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (liste.error()) {
        <sw-meldung>{{ t(fehler(liste.error())) }}</sw-meldung>
      }
      <sw-karte>
        <div class="tabelle">
          <table class="liste" data-test="aufzeichnungen">
            <tbody>
              @for (e of liste.value() ?? []; track e.id) {
                <tr>
                  <td>
                    <span class="punkt" [style.background]="farbe(e.typfarbe)"></span>
                    <span translate="no">{{ e.typname }}</span>
                  </td>
                  <td translate="no">{{ e.meldung }}</td>
                  <td>{{ e.alarmzeit | date: 'dd.MM.yyyy HH:mm' }}</td>
                  <td>
                    @if (e.aufzeichnung !== 'Aus') {
                      <span class="chip">{{ t('aufzeichnung.stand_' + e.aufzeichnung) }}</span>
                    } @else if (!e.beendet) {
                      <span class="chip">{{ t('aufzeichnung.einsatz_laeuft') }}</span>
                    }
                  </td>
                  <td class="knoepfe">
                    <a [routerLink]="[e.id]" data-test="replay-oeffnen">{{
                      t('aufzeichnung.replay')
                    }}</a>
                    @if (loeschen()) {
                      <button
                        type="button"
                        class="gefahr"
                        [disabled]="aktion.laeuft()"
                        (click)="entfernen(e.id)"
                        data-test="aufzeichnung-loeschen"
                      >
                        {{
                          t(
                            nachfrage() === e.id
                              ? 'aufzeichnung.wirklich_loeschen'
                              : 'aufzeichnung.loeschen'
                          )
                        }}
                      </button>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td class="hinweis">{{ t('aufzeichnung.keine') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </sw-karte>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Aufzeichnungen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly farbe = (f: string) => farbeOk(f);
  protected readonly loeschen = this.kontext.darf('purge');
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly liste = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(aufzeichnungenAbfragen, { mandant }),
  });

  /** Zweimal klicken: Spuren und Zeiträume werden gelöscht, Log und übrige Daten bleiben (AR-05). */
  protected async entfernen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('aufzeichnung.geloescht', () =>
        this.api.invoke(aufzeichnungLoeschen, { mandant: this.kontext.kennung(), id }),
      )
    ) {
      this.liste.reload();
    }
  }
}
