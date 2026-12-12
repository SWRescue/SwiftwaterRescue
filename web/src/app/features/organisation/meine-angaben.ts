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
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { Api } from '../../core/api/generiert/api';
import { meinTelefonAbfragen } from '../../core/api/generiert/fn/organisation/mein-telefon-abfragen';
import { meinTelefonSetzen } from '../../core/api/generiert/fn/organisation/mein-telefon-setzen';
import { meineAbwesenheitAendern } from '../../core/api/generiert/fn/verwaltung/meine-abwesenheit-aendern';
import { meineAbwesenheitBeenden } from '../../core/api/generiert/fn/verwaltung/meine-abwesenheit-beenden';
import { meineAbwesenheitErfassen } from '../../core/api/generiert/fn/verwaltung/meine-abwesenheit-erfassen';
import { meineAusbildungAbfragen } from '../../core/api/generiert/fn/verwaltung/meine-ausbildung-abfragen';
import { meineAusbildungEntfernen } from '../../core/api/generiert/fn/verwaltung/meine-ausbildung-entfernen';
import { meineAusbildungErfassen } from '../../core/api/generiert/fn/verwaltung/meine-ausbildung-erfassen';
import { meineRegelAendern } from '../../core/api/generiert/fn/verwaltung/meine-regel-aendern';
import { meineRegelEntfernen } from '../../core/api/generiert/fn/verwaltung/meine-regel-entfernen';
import { meineRegelErfassen } from '../../core/api/generiert/fn/verwaltung/meine-regel-erfassen';
import { meineVerfuegbarkeitAbfragen } from '../../core/api/generiert/fn/verwaltung/meine-verfuegbarkeit-abfragen';
import { AusbildungDto } from '../../core/api/generiert/models/ausbildung-dto';
import { AbwesenheitDto } from '../../core/api/generiert/models/abwesenheit-dto';
import { AbwesenheitSpeichernAnfrage } from '../../core/api/generiert/models/abwesenheit-speichern-anfrage';
import { RegelDto } from '../../core/api/generiert/models/regel-dto';
import { RegelSpeichernAnfrage } from '../../core/api/generiert/models/regel-speichern-anfrage';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { StandChip } from './ausbildung-stand';
import { OrganisationKontext, farbe } from './organisation-kontext';
import { AbwesenheitForm, RegelForm, RegelText, Stand } from './verfuegbarkeit-formulare';

/** Eigene Angaben in der Organisation: Einsatzfähigkeit, Abwesenheiten, Regeln, Gruppen, Ausbildung. */
@Component({
  selector: 'sw-meine-angaben',
  imports: [
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
    AbwesenheitForm,
    RegelForm,
    RegelText,
    Stand,
    StandChip,
  ],
  template: `
    <ng-container *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }

      <sw-karte [titel]="t('verfuegbarkeit.titel')" data-test="meine-verfuegbarkeit">
        @if (verfuegbarkeit.value(); as v) {
          <p>
            <sw-stand
              [einsatzfaehig]="v.stand.einsatzfaehig"
              [grund]="v.stand.grund"
              [bis]="v.stand.bis"
            />
          </p>
          <h3>{{ t('verfuegbarkeit.abwesenheiten') }}</h3>
          @for (a of v.abwesenheiten; track a.id) {
            @if (abwesenheitOffen() === a.id) {
              <sw-abwesenheit-form
                [wert]="a"
                [eigene]="true"
                [gesperrt]="aktion.laeuft()"
                (speichern)="abwesenheitSpeichern(a.id, $event)"
                (abbrechen)="abwesenheitOffen.set(null)"
              />
            } @else {
              <p>
                {{ t('verfuegbarkeit.' + a.art) }}: {{ a.von | date: 'dd.MM.yyyy HH:mm' }} –
                {{ a.bis ? (a.bis | date: 'dd.MM.yyyy HH:mm') : t('verfuegbarkeit.auf_weiteres') }}
                @if (a.bemerkung) {
                  <span class="hinweis" translate="no">· {{ a.bemerkung }}</span>
                }
                @if (a.mandanten.length) {
                  <span class="hinweis">· {{ t('verfuegbarkeit.nur_gewaehlte') }}</span>
                }
                <button type="button" (click)="abwesenheitOffen.set(a.id)">
                  {{ t('organisation.bearbeiten') }}
                </button>
                <button type="button" [disabled]="aktion.laeuft()" (click)="beenden(a)">
                  {{ t('verfuegbarkeit.beenden') }}
                </button>
              </p>
            }
          } @empty {
            <p class="hinweis">{{ t('verfuegbarkeit.keine_abwesenheit') }}</p>
          }
          @if (abwesenheitOffen() === 'neu') {
            <sw-abwesenheit-form
              [eigene]="true"
              [gesperrt]="aktion.laeuft()"
              (speichern)="abwesenheitSpeichern(null, $event)"
              (abbrechen)="abwesenheitOffen.set(null)"
            />
          } @else {
            <button type="button" (click)="abwesenheitOffen.set('neu')" data-test="abwesend-melden">
              {{ t('verfuegbarkeit.abwesend_melden') }}
            </button>
          }

          <h3>{{ t('verfuegbarkeit.regeln') }}</h3>
          <p class="hinweis">{{ t('verfuegbarkeit.regeln_erklaerung') }}</p>
          @for (r of v.regeln; track r.id) {
            @if (regelOffen() === r.id) {
              <sw-regel-form
                [wert]="r"
                [eigene]="true"
                [gesperrt]="aktion.laeuft()"
                (speichern)="regelSpeichern(r.id, $event)"
                (abbrechen)="regelOffen.set(null)"
              />
            } @else {
              <p>
                <sw-regel-text [regel]="r" />
                <button type="button" (click)="regelOffen.set(r.id)">
                  {{ t('organisation.bearbeiten') }}
                </button>
                <button type="button" [disabled]="aktion.laeuft()" (click)="regelEntfernen(r)">
                  {{ t('allgemein.loeschen') }}
                </button>
              </p>
            }
          }
          @if (regelOffen() === 'neu') {
            <sw-regel-form
              [eigene]="true"
              [gesperrt]="aktion.laeuft()"
              (speichern)="regelSpeichern(null, $event)"
              (abbrechen)="regelOffen.set(null)"
            />
          } @else if (v.regeln.length < 20) {
            <button type="button" (click)="regelOffen.set('neu')">
              {{ t('verfuegbarkeit.regel_neu') }}
            </button>
          }
        }
      </sw-karte>

      @if (telefon.value(); as tel) {
        <sw-karte [titel]="t('direktanruf.mein_telefon')" data-test="mein-telefon">
          @if (tel.selbst) {
            <form class="knoepfe" (ngSubmit)="telefonSpeichern()">
              <label class="feld">
                {{ t('direktanruf.telefon') }}
                <input
                  name="telefon"
                  type="tel"
                  autocomplete="tel"
                  maxlength="30"
                  [ngModel]="telefonEntwurf() ?? tel.telefon ?? ''"
                  (ngModelChange)="telefonEntwurf.set($event)"
                  data-test="telefon"
                />
              </label>
              <button type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
            </form>
          } @else {
            <p translate="no">{{ tel.telefon || '–' }}</p>
          }
          <p class="hinweis">
            {{ t(tel.selbst ? 'direktanruf.telefon_hinweis' : 'direktanruf.nur_verwaltung') }}
          </p>
        </sw-karte>
      }

      <sw-karte [titel]="t('gruppen.meine')" data-test="meine-gruppen">
        @for (g of meineGruppen(); track g.id) {
          <span class="chip"
            ><span class="punkt" [style.background]="farbe(g.farbe)"></span>
            <span translate="no">{{ g.name }}</span></span
          >
        } @empty {
          <p class="hinweis">{{ t('gruppen.keine_eigenen') }}</p>
        }
      </sw-karte>

      @if (ausbildung.value(); as a) {
        @if (a.faehigkeiten.length) {
          <sw-karte [titel]="t('ausbildung.meine')" data-test="meine-ausbildung">
            <div class="tabelle">
              <table class="liste">
                <tbody>
                  @for (f of a.faehigkeiten; track f.id) {
                    @let stand = staende().get(f.id);
                    @if (stand) {
                      <tr>
                        <td translate="no">{{ f.name }}</td>
                        <td><sw-ausbildung-stand [stand]="stand" /></td>
                        <td>
                          @for (e of eintraege().get(f.id) ?? []; track e.id) {
                            <div>
                              {{ e.datum | date: 'dd.MM.yyyy' }}
                              @if (e.selbstErfasst) {
                                <button
                                  type="button"
                                  [disabled]="aktion.laeuft()"
                                  (click)="ausbildungEntfernen(e.id)"
                                >
                                  {{ t('allgemein.loeschen') }}
                                </button>
                              }
                            </div>
                          }
                        </td>
                      </tr>
                    }
                  }
                </tbody>
              </table>
            </div>
            @if (selbstErfassbar().length) {
              <form class="knoepfe" (ngSubmit)="ausbildungErfassen()">
                <label class="feld">
                  {{ t('ausbildung.faehigkeit') }}
                  <select name="faehigkeit" [(ngModel)]="neueFaehigkeit" required>
                    @for (f of selbstErfassbar(); track f.id) {
                      <option [value]="f.id" translate="no">{{ f.name }}</option>
                    }
                  </select>
                </label>
                <label class="feld">
                  {{ t('ausbildung.datum') }}
                  <input name="datum" type="date" [(ngModel)]="neuesDatum" required />
                </label>
                <label class="feld">
                  {{ t('verfuegbarkeit.bemerkung') }}
                  <input name="bemerkung" [(ngModel)]="neueBemerkung" maxlength="500" />
                </label>
                <button type="submit" [disabled]="aktion.laeuft()">
                  {{ t('ausbildung.erfassen') }}
                </button>
              </form>
            }
          </sw-karte>
        }
      }
    </ng-container>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeineAngaben {
  private readonly api = inject(Api);
  private readonly sitzung = inject(SitzungService);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  private readonly mandant = () =>
    this.kontext.meineRechte.hasValue() ? this.kontext.kennung() : undefined;

  protected readonly verfuegbarkeit = resource({
    params: () => this.mandant(),
    loader: ({ params: mandant }) => this.api.invoke(meineVerfuegbarkeitAbfragen, { mandant }),
  });
  protected readonly ausbildung = resource({
    params: () => this.mandant(),
    loader: ({ params: mandant }) => this.api.invoke(meineAusbildungAbfragen, { mandant }),
  });

  protected readonly telefon = resource({
    params: () => this.mandant(),
    loader: ({ params: mandant }) => this.api.invoke(meinTelefonAbfragen, { mandant }),
  });
  protected readonly telefonEntwurf = signal<string | null>(null);

  protected readonly abwesenheitOffen = signal<string | null>(null);
  protected readonly regelOffen = signal<string | null>(null);
  protected readonly neueFaehigkeit = signal('');
  protected readonly neuesDatum = signal(new Date().toISOString().slice(0, 10));
  protected readonly neueBemerkung = signal('');

  protected readonly meineGruppen = computed(() => {
    const ich = this.sitzung.ich()?.id;
    return (this.kontext.gruppen.value() ?? []).filter(
      (g) => g.aktiv && !!ich && g.mitglieder.includes(ich),
    );
  });
  protected readonly staende = computed(
    () => new Map((this.ausbildung.value()?.person.staende ?? []).map((s) => [s.faehigkeitId, s])),
  );
  protected readonly eintraege = computed(() => {
    const karte = new Map<string, AusbildungDto[]>();
    for (const e of this.ausbildung.value()?.person.eintraege ?? []) {
      karte.set(e.faehigkeitId, [...(karte.get(e.faehigkeitId) ?? []), e]);
    }
    return karte;
  });
  protected readonly selbstErfassbar = computed(() =>
    (this.ausbildung.value()?.faehigkeiten ?? []).filter(
      (f) => f.aktiv && f.selbstErfassbar && this.staende().has(f.id),
    ),
  );

  protected async telefonSpeichern(): Promise<void> {
    const telefon = leer(this.telefonEntwurf() ?? this.telefon.value()?.telefon ?? '');
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(meinTelefonSetzen, { mandant: this.kontext.kennung(), body: { telefon } }),
      )
    ) {
      this.telefonEntwurf.set(null);
      this.telefon.reload();
    }
  }

  protected async abwesenheitSpeichern(
    id: string | null,
    body: AbwesenheitSpeichernAnfrage,
  ): Promise<void> {
    const mandant = this.kontext.kennung();
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      id
        ? this.api.invoke(meineAbwesenheitAendern, { mandant, id, body })
        : this.api.invoke(meineAbwesenheitErfassen, { mandant, body }),
    );
    if (ok) {
      this.abwesenheitOffen.set(null);
      this.verfuegbarkeit.reload();
    }
  }

  protected async beenden(a: AbwesenheitDto): Promise<void> {
    if (
      await this.aktion.ausfuehren('verfuegbarkeit.beendet', () =>
        this.api.invoke(meineAbwesenheitBeenden, { mandant: this.kontext.kennung(), id: a.id }),
      )
    ) {
      this.verfuegbarkeit.reload();
    }
  }

  protected async regelSpeichern(id: string | null, body: RegelSpeichernAnfrage): Promise<void> {
    const mandant = this.kontext.kennung();
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      id
        ? this.api.invoke(meineRegelAendern, { mandant, id, body })
        : this.api.invoke(meineRegelErfassen, { mandant, body }),
    );
    if (ok) {
      this.regelOffen.set(null);
      this.verfuegbarkeit.reload();
    }
  }

  protected async regelEntfernen(r: RegelDto): Promise<void> {
    if (
      await this.aktion.ausfuehren('verfuegbarkeit.regel_entfernt', () =>
        this.api.invoke(meineRegelEntfernen, { mandant: this.kontext.kennung(), id: r.id }),
      )
    ) {
      this.verfuegbarkeit.reload();
    }
  }

  protected async ausbildungErfassen(): Promise<void> {
    const faehigkeitId = this.neueFaehigkeit() || this.selbstErfassbar()[0]?.id;
    if (!faehigkeitId) {
      return;
    }
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(meineAusbildungErfassen, {
          mandant: this.kontext.kennung(),
          body: { faehigkeitId, datum: this.neuesDatum(), bemerkung: leer(this.neueBemerkung()) },
        }),
      )
    ) {
      this.neueBemerkung.set('');
      this.ausbildung.reload();
    }
  }

  protected async ausbildungEntfernen(id: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('ausbildung.entfernt', () =>
        this.api.invoke(meineAusbildungEntfernen, { mandant: this.kontext.kennung(), id }),
      )
    ) {
      this.ausbildung.reload();
    }
  }
}
