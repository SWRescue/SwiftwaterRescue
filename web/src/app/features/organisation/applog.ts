import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { applogAbfragen } from '../../core/api/generiert/fn/verwaltung/applog-abfragen';
import { LogeintragDto } from '../../core/api/generiert/models/logeintrag-dto';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from './organisation-kontext';

/** Technisches Applikationslog (VW-06): neuste zuerst, Filter nach Stufe und Text, je 200 weitere. */
@Component({
  selector: 'sw-applog',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('applog.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      <form class="knoepfe" (ngSubmit)="laden(false)">
        <label class="feld">
          <span class="unsichtbar">{{ t('applog.stufe') }}</span>
          <select name="stufe" [(ngModel)]="stufe">
            <option value="">{{ t('applog.alle_stufen') }}</option>
            <option value="info">{{ t('applog.info') }}</option>
            <option value="warnung">{{ t('applog.warnung') }}</option>
            <option value="fehler">{{ t('applog.fehler') }}</option>
          </select>
        </label>
        <label class="feld">
          <span class="unsichtbar">{{ t('allgemein.suchen') }}</span>
          <input
            name="suche"
            type="search"
            [placeholder]="t('allgemein.suchen')"
            [(ngModel)]="suche"
          />
        </label>
        <button type="submit" [disabled]="aktion.laeuft()">{{ t('applog.anzeigen') }}</button>
      </form>
      <div class="tabelle">
        <table class="liste" data-test="applog">
          <tbody>
            @for (e of eintraege(); track e.id) {
              <tr>
                <td class="hinweis">{{ e.zeit | date: 'dd.MM.yy HH:mm:ss' }}</td>
                <td>
                  <span
                    class="chip"
                    [class.warnung]="e.stufe === 'warnung'"
                    [class.schlecht]="e.stufe === 'fehler'"
                    >{{ t('applog.' + e.stufe) }}</span
                  >
                </td>
                <td translate="no">{{ e.bereich }}</td>
                <td translate="no">{{ e.text }}</td>
                <td translate="no" class="hinweis">{{ e.person ?? '' }}</td>
              </tr>
            } @empty {
              <tr>
                <td class="hinweis">{{ t('applog.leer') }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      @if (weitere()) {
        <button type="button" [disabled]="aktion.laeuft()" (click)="laden(true)">
          {{ t('applog.weitere') }}
        </button>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Applog {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly stufe = signal('');
  protected readonly suche = signal('');
  protected readonly eintraege = signal<LogeintragDto[]>([]);
  protected readonly weitere = signal(false);

  constructor() {
    void this.laden(false);
  }

  protected laden(anhaengen: boolean): Promise<boolean> {
    return this.aktion.ausfuehren(null, async () => {
      const vorher = anhaengen ? this.eintraege() : [];
      const seite = await this.api.invoke(applogAbfragen, {
        mandant: this.kontext.kennung(),
        vor: anhaengen ? vorher.at(-1)?.id : undefined,
        stufe: leer(this.stufe()) ?? undefined,
        suche: leer(this.suche()) ?? undefined,
      });
      this.eintraege.set([...vorher, ...seite.eintraege]);
      this.weitere.set(seite.weitere);
    });
  }
}
