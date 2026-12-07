import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { abwesenheitAendern } from '../../core/api/generiert/fn/verwaltung/abwesenheit-aendern';
import { abwesenheitBeenden } from '../../core/api/generiert/fn/verwaltung/abwesenheit-beenden';
import { abwesenheitErfassen } from '../../core/api/generiert/fn/verwaltung/abwesenheit-erfassen';
import { regelAendern } from '../../core/api/generiert/fn/verwaltung/regel-aendern';
import { regelEntfernen } from '../../core/api/generiert/fn/verwaltung/regel-entfernen';
import { regelErfassen } from '../../core/api/generiert/fn/verwaltung/regel-erfassen';
import { verfuegbarkeitAbfragen } from '../../core/api/generiert/fn/verwaltung/verfuegbarkeit-abfragen';
import { AbwesenheitSpeichernAnfrage } from '../../core/api/generiert/models/abwesenheit-speichern-anfrage';
import { RegelSpeichernAnfrage } from '../../core/api/generiert/models/regel-speichern-anfrage';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { Name } from './name';
import { OrganisationKontext } from './organisation-kontext';
import { AbwesenheitForm, RegelForm, RegelText, Stand } from './verfuegbarkeit-formulare';

/**
 * Abwesenheiten und Regeln aller Personen (EI-20, EI-39): wer jetzt nicht einsatzfähig ist, erfassen,
 * ändern und beenden. Einträge, die die Person für mehrere Organisationen erfasst hat, sind nur sichtbar.
 */
@Component({
  selector: 'sw-abwesenheiten',
  imports: [
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Meldung,
    Name,
    AbwesenheitForm,
    RegelForm,
    RegelText,
    Stand,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('verfuegbarkeit.verwaltung_titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      <div class="knoepfe">
        <label class="feld">
          <span class="unsichtbar">{{ t('allgemein.suchen') }}</span>
          <input
            type="search"
            [placeholder]="t('allgemein.suchen')"
            [ngModel]="suche()"
            (ngModelChange)="suche.set($event)"
          />
        </label>
        <label class="feld zeile">
          <input type="checkbox" [ngModel]="nurNicht()" (ngModelChange)="nurNicht.set($event)" />
          {{ t('verfuegbarkeit.nur_nicht_einsatzfaehig') }}
        </label>
      </div>
      <div class="tabelle">
        <table class="liste" data-test="verfuegbarkeit">
          <tbody>
            @for (z of zeilen(); track z.kontoId) {
              <tr>
                <td><sw-name [kontoId]="z.kontoId" /></td>
                <td>
                  <sw-stand
                    [einsatzfaehig]="z.stand.einsatzfaehig"
                    [grund]="z.stand.grund"
                    [bis]="z.stand.bis"
                  />
                </td>
                <td>
                  @for (a of z.abwesenheiten; track a.id) {
                    @if (offen() === a.id) {
                      <sw-abwesenheit-form
                        [wert]="a"
                        [gesperrt]="aktion.laeuft()"
                        (speichern)="abwesenheit(z.kontoId, a.id, $event)"
                        (abbrechen)="offen.set(null)"
                      />
                    } @else {
                      <div>
                        {{ t('verfuegbarkeit.' + a.art) }}: {{ a.von | date: 'dd.MM.yy HH:mm' }} –
                        {{
                          a.bis
                            ? (a.bis | date: 'dd.MM.yy HH:mm')
                            : t('verfuegbarkeit.auf_weiteres')
                        }}
                        @if (a.bemerkung) {
                          <span class="hinweis" translate="no">· {{ a.bemerkung }}</span>
                        }
                        @if (a.aenderbar) {
                          <button type="button" (click)="offen.set(a.id)">
                            {{ t('organisation.bearbeiten') }}
                          </button>
                          <button
                            type="button"
                            [disabled]="aktion.laeuft()"
                            (click)="beenden(z.kontoId, a.id)"
                          >
                            {{ t('verfuegbarkeit.beenden') }}
                          </button>
                        } @else {
                          <span class="hinweis" [title]="t('verfuegbarkeit.nicht_aenderbar')"
                            >🔒</span
                          >
                        }
                      </div>
                    }
                  }
                  @for (r of z.regeln; track r.id) {
                    @if (offen() === r.id) {
                      <sw-regel-form
                        [wert]="r"
                        [gesperrt]="aktion.laeuft()"
                        (speichern)="regel(z.kontoId, r.id, $event)"
                        (abbrechen)="offen.set(null)"
                      />
                    } @else {
                      <div>
                        <sw-regel-text [regel]="r" />
                        @if (r.aenderbar) {
                          <button type="button" (click)="offen.set(r.id)">
                            {{ t('organisation.bearbeiten') }}
                          </button>
                          <button
                            type="button"
                            [disabled]="aktion.laeuft()"
                            (click)="regelLoeschen(z.kontoId, r.id)"
                          >
                            {{ t('allgemein.loeschen') }}
                          </button>
                        } @else {
                          <span class="hinweis" [title]="t('verfuegbarkeit.nicht_aenderbar')"
                            >🔒</span
                          >
                        }
                      </div>
                    }
                  }
                  @if (offen() === 'a:' + z.kontoId) {
                    <sw-abwesenheit-form
                      [gesperrt]="aktion.laeuft()"
                      (speichern)="abwesenheit(z.kontoId, null, $event)"
                      (abbrechen)="offen.set(null)"
                    />
                  } @else if (offen() === 'r:' + z.kontoId) {
                    <sw-regel-form
                      [gesperrt]="aktion.laeuft()"
                      (speichern)="regel(z.kontoId, null, $event)"
                      (abbrechen)="offen.set(null)"
                    />
                  } @else {
                    <div class="knoepfe">
                      <button type="button" (click)="offen.set('a:' + z.kontoId)">
                        {{ t('verfuegbarkeit.abwesenheit_neu') }}
                      </button>
                      <button type="button" (click)="offen.set('r:' + z.kontoId)">
                        {{ t('verfuegbarkeit.regel_neu') }}
                      </button>
                    </div>
                  }
                </td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <p class="hinweis">{{ t('verfuegbarkeit.verwaltung_erklaerung') }}</p>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Abwesenheiten {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly offen = signal<string | null>(null);
  protected readonly suche = signal('');
  protected readonly nurNicht = signal(false);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(verfuegbarkeitAbfragen, { mandant }),
  });

  protected readonly zeilen = computed(() => {
    const d = this.daten.value();
    if (!d) {
      return [];
    }
    const namen = this.kontext.namen();
    const suche = this.suche().trim().toLowerCase();
    return d.staende
      .filter((s) => !this.nurNicht() || !s.einsatzfaehig)
      .filter((s) => !suche || (namen.get(s.kontoId) ?? '').toLowerCase().includes(suche))
      .map((stand) => ({
        kontoId: stand.kontoId,
        stand,
        abwesenheiten: d.abwesenheiten.filter((a) => a.kontoId === stand.kontoId),
        regeln: d.regeln.filter((r) => r.kontoId === stand.kontoId),
      }))
      .sort((a, b) => (namen.get(a.kontoId) ?? '').localeCompare(namen.get(b.kontoId) ?? ''));
  });

  protected abwesenheit(
    kontoId: string,
    id: string | null,
    body: AbwesenheitSpeichernAnfrage,
  ): Promise<void> {
    const mandant = this.kontext.kennung();
    return this.nachher(() =>
      id
        ? this.api.invoke(abwesenheitAendern, { mandant, kontoId, id, body })
        : this.api.invoke(abwesenheitErfassen, { mandant, kontoId, body }),
    );
  }

  protected beenden(kontoId: string, id: string): Promise<void> {
    return this.nachher(() =>
      this.api.invoke(abwesenheitBeenden, { mandant: this.kontext.kennung(), kontoId, id }),
    );
  }

  protected regel(kontoId: string, id: string | null, body: RegelSpeichernAnfrage): Promise<void> {
    const mandant = this.kontext.kennung();
    return this.nachher(() =>
      id
        ? this.api.invoke(regelAendern, { mandant, kontoId, id, body })
        : this.api.invoke(regelErfassen, { mandant, kontoId, body }),
    );
  }

  protected regelLoeschen(kontoId: string, id: string): Promise<void> {
    return this.nachher(() =>
      this.api.invoke(regelEntfernen, { mandant: this.kontext.kennung(), kontoId, id }),
    );
  }

  private async nachher(aufgabe: () => Promise<unknown>): Promise<void> {
    if (await this.aktion.ausfuehren('organisation.gespeichert', aufgabe)) {
      this.offen.set(null);
      this.daten.reload();
    }
  }
}
