import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { einsatzeinstellungenSpeichern } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatzeinstellungen-speichern';
import { einsatztypAendern } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatztyp-aendern';
import { einsatztypAnlegen } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatztyp-anlegen';
import { einsatztypEntfernen } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatztyp-entfernen';
import { einsatztypenOrdnen } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatztypen-ordnen';
import { EinsatzeinstellungenDto } from '../../core/api/generiert/models/einsatzeinstellungen-dto';
import { EinsatztypDto } from '../../core/api/generiert/models/einsatztyp-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';
import { ALARMSTUFEN, BEZUEGE, KATEGORIEN, Konfiguration } from './konfiguration';

interface Entwurf {
  id: string | null;
  vorlageId: string | null;
  name: string;
  farbe: string;
  kategorie: string;
  alarmstufe: string;
  stufeNachrichten: string;
  stufeEnde: string;
  uebungsmodusKritisch: boolean;
  aufzeichnung: boolean;
  helikopter: boolean;
  einzelpersonen: boolean;
  fuerAlleSichtbar: boolean;
  planungen: boolean;
  bezug: string;
  ton: string;
  gruppenAus: string[];
  gruppenVorauswahl: string[];
  startrollen: string[];
  aktiv: boolean;
}

/** Einsatztypen je Kategorie (EI-03) und Einstellungen für alle Einsätze (EI-04). */
@Component({
  selector: 'sw-einsatztypen',
  imports: [AenderungenMelden, TranslocoDirective, FormsModule, Karte, Meldung],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <div class="knoepfe">
        <h2>{{ t('einsatztyp.titel') }}</h2>
        <button type="button" (click)="neu()" data-test="einsatztyp-neu">
          {{ t('einsatztyp.neu') }}
        </button>
      </div>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (konfiguration.daten.error()) {
        <sw-meldung>{{ t(fehler(konfiguration.daten.error())) }}</sw-meldung>
      }

      @if (entwurf(); as e) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="speichern()" data-test="einsatztyp-form">
            @if (!e.id) {
              <label class="feld">
                {{ t('einsatztyp.vorlage') }}
                <select
                  name="vorlage"
                  [ngModel]="e.vorlageId"
                  (ngModelChange)="vorlageWaehlen($event)"
                >
                  <option [ngValue]="null">{{ t('einsatztyp.ohne_vorlage') }}</option>
                  @for (typ of typen(); track typ.id) {
                    <option [ngValue]="typ.id" translate="no">{{ typ.name }}</option>
                  }
                </select>
                <small class="hinweis">{{ t('einsatztyp.vorlage_hinweis') }}</small>
              </label>
            }
            <label class="feld">
              {{ t('einsatztyp.name') }}
              <input name="name" [(ngModel)]="e.name" required maxlength="60" />
            </label>
            <label class="feld zeile">
              {{ t('einsatztyp.farbe') }}
              <input name="farbe" type="color" [(ngModel)]="e.farbe" />
            </label>
            <label class="feld">
              {{ t('einsatztyp.kategorie') }}
              <select name="kategorie" [(ngModel)]="e.kategorie">
                @for (k of kategorien; track k) {
                  <option [value]="k">{{ t('kategorie.' + k) }}</option>
                }
              </select>
              <small class="hinweis">{{ t('kategorie.hinweis_' + e.kategorie) }}</small>
            </label>
            @if (e.kategorie !== 'Sekundaer') {
              <label class="feld">
                {{ t('einsatztyp.alarmstufe') }}
                <select name="alarmstufe" [(ngModel)]="e.alarmstufe">
                  @for (s of stufen; track s) {
                    <option [value]="s">{{ t('alarmstufe.' + s) }}</option>
                  }
                </select>
                <small class="hinweis">{{ t('alarmstufe.hinweis_' + e.alarmstufe) }}</small>
              </label>
              <label class="feld zeile">
                <input name="uebung" type="checkbox" [(ngModel)]="e.uebungsmodusKritisch" />
                {{ t('einsatztyp.uebungsmodus_kritisch') }}
              </label>
            }
            <label class="feld">
              {{ t('einsatztyp.stufe_nachrichten') }}
              <select name="stufeNachrichten" [(ngModel)]="e.stufeNachrichten">
                <option value="">{{ t('einsatztyp.stufe_abgeleitet') }}</option>
                @for (s of stufen; track s) {
                  <option [value]="s">{{ t('alarmstufe.' + s) }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('einsatztyp.stufe_ende') }}
              <select name="stufeEnde" [(ngModel)]="e.stufeEnde">
                <option value="">{{ t('einsatztyp.stufe_abgeleitet') }}</option>
                @for (s of stufen; track s) {
                  <option [value]="s">{{ t('alarmstufe.' + s) }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('einsatztyp.ton') }}
              <select name="ton" [(ngModel)]="e.ton">
                <option value="">{{ t('einsatztyp.ton_vorgabe') }}</option>
                <option value="system">{{ t('ton.system') }}</option>
                @for (ton of toene(); track ton.schluessel) {
                  <option [value]="ton.schluessel">{{ t('ton.' + ton.schluessel) }}</option>
                }
              </select>
            </label>
            @if (e.kategorie !== 'Primaer') {
              <label class="feld">
                {{ t('einsatztyp.bezug') }}
                <select name="bezug" [(ngModel)]="e.bezug">
                  @for (b of bezuege; track b) {
                    <option [value]="b">{{ t('bezug.' + b) }}</option>
                  }
                </select>
              </label>
            }
            @for (f of schalter; track f) {
              <label class="feld zeile">
                <input type="checkbox" [name]="f" [(ngModel)]="e[f]" />
                {{ t('einsatztyp.' + f) }}
              </label>
            }
            <label class="feld zeile">
              <input name="aktiv" type="checkbox" [(ngModel)]="e.aktiv" />
              {{ t('einsatztyp.aktiv') }}
            </label>
            <fieldset>
              <legend>{{ t('einsatztyp.startrollen') }}</legend>
              <small class="hinweis">{{ t('einsatztyp.startrollen_hinweis') }}</small>
              @for (rolle of rollen(); track rolle.id) {
                <label class="feld zeile">
                  <input
                    type="checkbox"
                    [checked]="e.startrollen.includes(rolle.id)"
                    (change)="umschalten(e, 'startrollen', rolle.id, $any($event.target).checked)"
                  />
                  <span translate="no">{{ rolle.name }}</span>
                </label>
              }
            </fieldset>
            @if (gruppen().length) {
              <fieldset>
                <legend>{{ t('einsatztyp.gruppen') }}</legend>
                <div class="tabelle">
                  <table class="liste">
                    <thead>
                      <tr>
                        <th>{{ t('gruppen.titel') }}</th>
                        <th>{{ t('einsatztyp.aufbietbar') }}</th>
                        <th>{{ t('einsatztyp.vorausgewaehlt') }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (g of gruppen(); track g.id) {
                        <tr>
                          <td>
                            <span class="punkt" [style.background]="farbe(g.farbe)"></span>
                            <span translate="no">{{ g.name }}</span>
                          </td>
                          <td>
                            <input
                              type="checkbox"
                              [attr.aria-label]="t('einsatztyp.aufbietbar')"
                              [checked]="!e.gruppenAus.includes(g.id)"
                              (change)="
                                umschalten(e, 'gruppenAus', g.id, !$any($event.target).checked)
                              "
                            />
                          </td>
                          <td>
                            <input
                              type="checkbox"
                              [attr.aria-label]="t('einsatztyp.vorausgewaehlt')"
                              [disabled]="e.gruppenAus.includes(g.id)"
                              [checked]="e.gruppenVorauswahl.includes(g.id)"
                              (change)="
                                umschalten(
                                  e,
                                  'gruppenVorauswahl',
                                  g.id,
                                  $any($event.target).checked
                                )
                              "
                            />
                          </td>
                        </tr>
                      }
                    </tbody>
                  </table>
                </div>
              </fieldset>
            }
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="entwurf.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
              @if (e.id) {
                <button
                  class="gefahr"
                  type="button"
                  [disabled]="aktion.laeuft()"
                  (click)="entfernen(e.id)"
                >
                  {{
                    t(nachfrage() === e.id ? 'allgemein.wirklich_loeschen' : 'allgemein.loeschen')
                  }}
                </button>
              }
            </div>
          </form>
        </sw-karte>
      }

      @for (k of kategorien; track k) {
        @let liste = jeKategorie().get(k) ?? [];
        @if (liste.length) {
          <h3>{{ t('kategorie.' + k) }}</h3>
          <div class="tabelle">
            <table class="liste" [attr.data-test]="'einsatztypen-' + k">
              <tbody>
                @for (typ of liste; track typ.id; let i = $index) {
                  <tr>
                    <td>
                      <span class="punkt" [style.background]="farbe(typ.farbe)"></span>
                      <span translate="no">{{ typ.name }}</span>
                      @if (!typ.aktiv) {
                        <span class="chip">{{ t('einsatztyp.inaktiv') }}</span>
                      }
                    </td>
                    <td>{{ t('alarmstufe.' + typ.alarmstufe) }}</td>
                    <td class="knoepfe">
                      <button
                        type="button"
                        [disabled]="i === 0 || aktion.laeuft()"
                        [attr.aria-label]="t('einsatztyp.hoeher')"
                        (click)="verschieben(typ, -1)"
                      >
                        ↑
                      </button>
                      <button
                        type="button"
                        [disabled]="i === liste.length - 1 || aktion.laeuft()"
                        [attr.aria-label]="t('einsatztyp.tiefer')"
                        (click)="verschieben(typ, 1)"
                      >
                        ↓
                      </button>
                      <button type="button" (click)="bearbeiten(typ)">
                        {{ t('organisation.bearbeiten') }}
                      </button>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      }

      @if (einstellungen(); as s) {
        <h2>{{ t('einsatzeinstellungen.titel') }}</h2>
        <sw-karte>
          <form
            swAenderungen
            (ngSubmit)="einstellungenSpeichern(s)"
            data-test="einsatzeinstellungen"
          >
            <label class="feld">
              {{ t('einsatzeinstellungen.standard_ton') }}
              <select name="standardTon" [(ngModel)]="s.standardTon">
                <option value="system">{{ t('ton.system') }}</option>
                @for (ton of toene(); track ton.schluessel) {
                  <option [value]="ton.schluessel">{{ t('ton.' + ton.schluessel) }}</option>
                }
              </select>
            </label>
            <label class="feld zeile">
              <input name="ohneRolle" type="checkbox" [(ngModel)]="s.nachrichtenOhneRolle" />
              {{ t('einsatzeinstellungen.nachrichten_ohne_rolle') }}
            </label>
            <label class="feld zeile">
              <input name="alleLesen" type="checkbox" [(ngModel)]="s.alleNachrichtenLesen" />
              {{ t('einsatzeinstellungen.alle_nachrichten_lesen') }}
            </label>
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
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
export class Einsatztypen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;
  protected readonly kategorien = KATEGORIEN;
  protected readonly stufen = ALARMSTUFEN;
  protected readonly bezuege = BEZUEGE;
  protected readonly schalter = [
    'aufzeichnung',
    'helikopter',
    'einzelpersonen',
    'fuerAlleSichtbar',
    'planungen',
  ] as const;

  protected readonly entwurf = signal<Entwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);

  protected readonly typen = computed(() => this.konfiguration.daten.value()?.einsatztypen ?? []);
  protected readonly jeKategorie = computed(() => {
    const karte = new Map<string, EinsatztypDto[]>();
    for (const typ of this.typen()) {
      karte.set(typ.kategorie, [...(karte.get(typ.kategorie) ?? []), typ]);
    }
    return karte;
  });
  protected readonly toene = computed(() => this.konfiguration.daten.value()?.toene ?? []);
  protected readonly rollen = computed(
    () => this.konfiguration.daten.value()?.benutzerrollen ?? [],
  );
  protected readonly gruppen = computed(() =>
    (this.kontext.gruppen.value() ?? []).filter((g) => g.aktiv),
  );
  /** Bearbeitbare Kopie der Einstellungen. */
  protected readonly einstellungen = computed(() => {
    const s = this.konfiguration.daten.value()?.einstellungen;
    return s ? { ...s } : null;
  });

  protected neu(): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      id: null,
      vorlageId: null,
      name: '',
      farbe: '#1d7fd1',
      kategorie: 'Primaer',
      alarmstufe: 'Kritisch',
      stufeNachrichten: '',
      stufeEnde: '',
      uebungsmodusKritisch: false,
      aufzeichnung: false,
      helikopter: false,
      einzelpersonen: false,
      fuerAlleSichtbar: false,
      planungen: false,
      bezug: 'Optional',
      ton: '',
      gruppenAus: [],
      gruppenVorauswahl: [],
      startrollen: [],
      aktiv: true,
    });
  }

  protected bearbeiten(typ: EinsatztypDto): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      ...typ,
      vorlageId: null,
      stufeNachrichten: typ.stufeNachrichten ?? '',
      stufeEnde: typ.stufeEnde ?? '',
      ton: typ.ton ?? '',
      gruppenAus: [...typ.gruppenAus],
      gruppenVorauswahl: [...typ.gruppenVorauswahl],
      startrollen: [...typ.startrollen],
    });
  }

  /** Vorlage gewählt: ihre Einstellungen übernehmen; die Funktionen übernimmt der Server. */
  protected vorlageWaehlen(id: string | null): void {
    const vorlage = this.typen().find((t) => t.id === id);
    const e = this.entwurf();
    if (!e) {
      return;
    }
    if (!vorlage) {
      this.entwurf.set({ ...e, vorlageId: null });
      return;
    }
    this.bearbeiten(vorlage);
    this.entwurf.update(
      (neu) => neu && { ...neu, id: null, vorlageId: id, name: e.name, aktiv: true },
    );
  }

  protected umschalten(
    e: Entwurf,
    liste: 'gruppenAus' | 'gruppenVorauswahl' | 'startrollen',
    id: string,
    an: boolean,
  ): void {
    e[liste] = an ? [...e[liste], id] : e[liste].filter((x) => x !== id);
    if (liste === 'gruppenAus' && an) {
      e.gruppenVorauswahl = e.gruppenVorauswahl.filter((x) => x !== id);
    }
    this.entwurf.set({ ...e });
  }

  protected async speichern(): Promise<void> {
    const e = this.entwurf();
    if (!e) {
      return;
    }
    const mandant = this.kontext.kennung();
    const body = {
      name: e.name.trim(),
      farbe: e.farbe,
      kategorie: e.kategorie,
      alarmstufe: e.alarmstufe,
      stufeNachrichten: e.stufeNachrichten || null,
      stufeEnde: e.stufeEnde || null,
      uebungsmodusKritisch: e.uebungsmodusKritisch,
      aufzeichnung: e.aufzeichnung,
      helikopter: e.helikopter,
      einzelpersonen: e.einzelpersonen,
      fuerAlleSichtbar: e.fuerAlleSichtbar,
      planungen: e.planungen,
      bezug: e.bezug,
      ton: e.ton || null,
      funktionenAus: null,
      gruppenAus: e.gruppenAus,
      gruppenVorauswahl: e.gruppenVorauswahl,
      startrollen: e.startrollen,
      aktiv: e.aktiv,
      vorlageId: e.id ? null : e.vorlageId,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      e.id
        ? this.api.invoke(einsatztypAendern, { mandant, id: e.id, body })
        : this.api.invoke(einsatztypAnlegen, { mandant, body }),
    );
    if (ok) {
      this.entwurf.set(null);
      this.konfiguration.daten.reload();
    }
  }

  protected async entfernen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    const ok = await this.aktion.ausfuehren('einsatztyp.geloescht', () =>
      this.api.invoke(einsatztypEntfernen, { mandant: this.kontext.kennung(), id }),
    );
    if (ok) {
      this.entwurf.set(null);
      this.konfiguration.daten.reload();
    }
  }

  protected async verschieben(typ: EinsatztypDto, richtung: number): Promise<void> {
    const ids = this.typen().map((t) => t.id);
    const liste = this.jeKategorie().get(typ.kategorie) ?? [];
    const nachbar = liste[liste.indexOf(typ) + richtung];
    if (!nachbar) {
      return;
    }
    const a = ids.indexOf(typ.id);
    const b = ids.indexOf(nachbar.id);
    [ids[a], ids[b]] = [ids[b], ids[a]];
    const ok = await this.aktion.ausfuehren(null, () =>
      this.api.invoke(einsatztypenOrdnen, { mandant: this.kontext.kennung(), body: { ids } }),
    );
    if (ok) {
      this.konfiguration.daten.reload();
    }
  }

  protected async einstellungenSpeichern(s: EinsatzeinstellungenDto): Promise<void> {
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(einsatzeinstellungenSpeichern, { mandant: this.kontext.kennung(), body: s }),
    );
    if (ok) {
      this.konfiguration.daten.reload();
    }
  }
}
