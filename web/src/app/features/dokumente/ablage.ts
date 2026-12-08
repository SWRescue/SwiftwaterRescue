import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { ablageAbfragen } from '../../core/api/generiert/fn/dokumente/ablage-abfragen';
import { ablageSuchen } from '../../core/api/generiert/fn/dokumente/ablage-suchen';
import { bestaetigungErinnern } from '../../core/api/generiert/fn/dokumente/bestaetigung-erinnern';
import { bestaetigungenAbfragen } from '../../core/api/generiert/fn/dokumente/bestaetigungen-abfragen';
import { eintragAbfragen } from '../../core/api/generiert/fn/dokumente/eintrag-abfragen';
import { eintragAendern } from '../../core/api/generiert/fn/dokumente/eintrag-aendern';
import { eintragAnlegen } from '../../core/api/generiert/fn/dokumente/eintrag-anlegen';
import { eintragBestaetigen } from '../../core/api/generiert/fn/dokumente/eintrag-bestaetigen';
import { eintragLoeschen } from '../../core/api/generiert/fn/dokumente/eintrag-loeschen';
import { eintragVerschieben } from '../../core/api/generiert/fn/dokumente/eintrag-verschieben';
import { favoritEntfernen } from '../../core/api/generiert/fn/dokumente/favorit-entfernen';
import { favoritSetzen } from '../../core/api/generiert/fn/dokumente/favorit-setzen';
import { versionWiederherstellen } from '../../core/api/generiert/fn/dokumente/version-wiederherstellen';
import { vorschlagSenden } from '../../core/api/generiert/fn/dokumente/vorschlag-senden';
import { BestaetigungenDto } from '../../core/api/generiert/models/bestaetigungen-dto';
import { EintragAnfrage } from '../../core/api/generiert/models/eintrag-anfrage';
import { EintragDto } from '../../core/api/generiert/models/eintrag-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { umschalten } from '../lage-verwaltung/lage-einstellungen';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Dateien, baum, groesse, sichererLink } from './dateien';
import { Vorschlaege } from './vorschlaege';

/** Formular eines Eintrags (Seite, Link oder Angaben einer Datei). */
interface Formular {
  id: string | null;
  ordnerId: string;
  art: string;
  titel: string;
  beschreibung: string;
  schlagwoerter: string;
  inhalt: string;
  url: string;
  aktiv: boolean;
  offline: boolean;
  ueberpruefenBis: string;
  pflicht: string;
  gruppen: string[];
  fristTage: number | null;
  nurWesentlich: boolean;
  wesentlich: boolean;
  einsatztypen: string[];
  standorte: string[];
}

/** Vorschlag zu einem Ordner oder Eintrag (DO-10). */
interface VorschlagFormular {
  art: string;
  ordnerId: string;
  eintragId: string | null;
  titel: string;
  text: string;
  datei: File | null;
}

/** Einträge, die als «neu» gelten (Tage). */
const NEU_TAGE = 14;

/**
 * Dokumentenablage für alle Mitglieder (DO-01 bis DO-10): Startseite mit Abschnitten, Ordner, Suche im Volltext,
 * Eintrag mit Versionen, Lesebestätigung und Favorit; mit Redaktion im Ordner auch Anlegen, Hochladen und Ändern.
 */
@Component({
  selector: 'sw-ablage',
  imports: [
    TranslocoDirective,
    FormsModule,
    DatePipe,
    NgTemplateOutlet,
    Karte,
    Meldung,
    Vorschlaege,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('dokumente.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (ablage.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      <nav class="knoepfe">
        <button type="button" [class.primaer]="ansicht() === 'ablage'" (click)="zeigen('ablage')">
          {{ t('dokumente.ablage') }}
        </button>
        <button
          type="button"
          data-test="vorschlaege"
          [class.primaer]="ansicht() === 'vorschlaege'"
          (click)="zeigen('vorschlaege')"
        >
          {{ t('dokumente.vorschlaege') }}
          @if (offene() > 0) {
            <span class="chip warnung">{{ offene() }}</span>
          }
        </button>
      </nav>

      @if (ansicht() === 'vorschlaege') {
        <sw-vorschlaege [eingang]="eingang()" (geaendert)="ablage.reload()" />
      } @else if (ablage.value(); as a) {
        <form class="suche" (ngSubmit)="suchen()">
          <input
            name="begriff"
            type="search"
            data-test="suche"
            [placeholder]="t('dokumente.suchen')"
            [(ngModel)]="begriff"
          />
          <button type="submit">{{ t('dokumente.suchen_knopf') }}</button>
        </form>
        @if (treffer(); as liste) {
          <sw-karte [titel]="t('dokumente.treffer')">
            <ul class="liste" data-test="treffer">
              @for (h of liste; track $index) {
                <li>
                  <button type="button" class="link" (click)="oeffnen(h.eintragId)">
                    <b translate="no">{{ h.titel }}</b>
                  </button>
                  <small>
                    {{ t('dokumente.feld.' + h.feld) }}
                    @if (h.seite) {
                      · {{ t('dokumente.seite', { seite: h.seite }) }}
                    }
                  </small>
                  @if (h.ausschnitt) {
                    <div class="ausschnitt" translate="no">{{ h.ausschnitt }}</div>
                  }
                </li>
              } @empty {
                <li class="hinweis">{{ t('dokumente.keine_treffer') }}</li>
              }
            </ul>
          </sw-karte>
        }

        <div class="spalten">
          <aside class="ordner">
            <button type="button" class="link" [class.aktiv]="!ordnerId()" (click)="waehlen(null)">
              {{ t('dokumente.start') }}
            </button>
            @for (z of ordnerBaum(); track z.o.id) {
              <button
                type="button"
                class="link"
                [style.padding-left.rem]="0.4 + z.tiefe"
                [class.aktiv]="ordnerId() === z.o.id"
                (click)="waehlen(z.o.id)"
              >
                <span translate="no">{{ z.o.name }}</span>
                @if (z.o.eingeschraenkt) {
                  <span [title]="t('dokumente.eingeschraenkt')">🔒</span>
                }
                @if (a.personenOrdnen && z.o.personen !== null) {
                  <small>({{ z.o.personen }})</small>
                }
              </button>
            }
          </aside>

          <div class="inhalt">
            @if (ordner(); as o) {
              <h3 translate="no">{{ o.name }}</h3>
              <div class="knoepfe">
                @if (o.redigieren) {
                  <button type="button" data-test="neue-seite" (click)="neu(o.id, 'seite')">
                    {{ t('dokumente.neue_seite') }}
                  </button>
                  <button type="button" (click)="neu(o.id, 'link')">
                    {{ t('dokumente.neuer_link') }}
                  </button>
                  <label class="knopf">
                    {{ t('dokumente.datei_hochladen') }}
                    <input
                      type="file"
                      class="unsichtbar"
                      data-test="datei"
                      (change)="hochladen(o.id, $event)"
                    />
                  </label>
                }
                @if (o.darfVorschlagen && !o.redigieren) {
                  <button type="button" (click)="vorschlagen('neu', o.id, null)">
                    {{ t('dokumente.vorschlagen') }}
                  </button>
                }
              </div>
              <ul class="liste" data-test="eintraege">
                @for (e of eintraegeImOrdner(); track e.id) {
                  <li>
                    <ng-container
                      *ngTemplateOutlet="zeile; context: { $implicit: e }"
                    ></ng-container>
                  </li>
                } @empty {
                  <li class="hinweis">{{ t('dokumente.ordner_leer') }}</li>
                }
              </ul>
            } @else {
              @for (s of a.abschnitte; track s) {
                @switch (s) {
                  @case ('bestaetigen') {
                    @if (zuBestaetigen().length) {
                      <h3>{{ t('dokumente.abschnitt.bestaetigen') }}</h3>
                      <ul class="liste" data-test="zu-bestaetigen">
                        @for (e of zuBestaetigen(); track e.id) {
                          <li>
                            <ng-container
                              *ngTemplateOutlet="zeile; context: { $implicit: e }"
                            ></ng-container>
                          </li>
                        }
                      </ul>
                    }
                  }
                  @case ('favoriten') {
                    @if (favoriten().length) {
                      <h3>{{ t('dokumente.abschnitt.favoriten') }}</h3>
                      <ul class="liste">
                        @for (e of favoriten(); track e.id) {
                          <li>
                            <ng-container
                              *ngTemplateOutlet="zeile; context: { $implicit: e }"
                            ></ng-container>
                          </li>
                        }
                      </ul>
                    }
                  }
                  @case ('zuletzt') {
                    @if (zuletzt().length) {
                      <h3>{{ t('dokumente.abschnitt.zuletzt') }}</h3>
                      <ul class="liste">
                        @for (e of zuletzt(); track e.id) {
                          <li>
                            <ng-container
                              *ngTemplateOutlet="zeile; context: { $implicit: e }"
                            ></ng-container>
                          </li>
                        }
                      </ul>
                    }
                  }
                  @case ('standorte') {
                    @if (mitStandort().length) {
                      <h3>{{ t('dokumente.abschnitt.standorte') }}</h3>
                      <ul class="liste">
                        @for (e of mitStandort(); track e.id) {
                          <li>
                            <ng-container
                              *ngTemplateOutlet="zeile; context: { $implicit: e }"
                            ></ng-container>
                          </li>
                        }
                      </ul>
                    }
                  }
                  @case ('ordner') {
                    <h3>{{ t('dokumente.abschnitt.ordner') }}</h3>
                    <div class="knoepfe">
                      @for (o of oberste(); track o.id) {
                        <button type="button" (click)="waehlen(o.id)">
                          📁 <span translate="no">{{ o.name }}</span>
                          <small>({{ o.eintraege }})</small>
                        </button>
                      }
                    </div>
                  }
                  @case ('neu') {
                    @if (neue().length) {
                      <h3>{{ t('dokumente.abschnitt.neu') }}</h3>
                      <ul class="liste">
                        @for (e of neue(); track e.id) {
                          <li>
                            <ng-container
                              *ngTemplateOutlet="zeile; context: { $implicit: e }"
                            ></ng-container>
                          </li>
                        }
                      </ul>
                    }
                  }
                }
              }
              @if (!a.eintraege.length) {
                <p class="hinweis">{{ t('dokumente.leer') }}</p>
              }
            }
          </div>
        </div>

        <ng-template #zeile let-e>
          <button type="button" class="link" (click)="oeffnen(e.id)">
            {{ symbol(e) }} <b translate="no">{{ e.titel }}</b>
          </button>
          @if (e.favorit) {
            <span [title]="t('dokumente.favorit')">★</span>
          }
          @if (e.pflichtig && !e.bestaetigt) {
            <span class="chip warnung">{{ t('dokumente.bestaetigen_offen') }}</span>
          }
          @if (!e.aktiv) {
            <span class="chip">{{ t('dokumente.inaktiv') }}</span>
          }
          <small>· {{ e.geaendert | date: 'shortDate' }}</small>
        </ng-template>
      }

      @if (detail.value(); as d) {
        <sw-karte [titel]="d.eintrag.titel" data-test="detail">
          <p class="pfad" translate="no">{{ d.pfad.join(' › ') }}</p>
          @if (d.eintrag.beschreibung) {
            <p translate="no">{{ d.eintrag.beschreibung }}</p>
          }
          @if (d.eintrag.schlagwoerter.length) {
            <p>
              @for (w of d.eintrag.schlagwoerter; track w) {
                <span class="chip" translate="no">{{ w }}</span>
              }
            </p>
          }
          @if (d.inhalt) {
            <div class="seite-text" translate="no" data-test="inhalt">{{ d.inhalt }}</div>
          }
          @if (link(d.eintrag.url); as url) {
            <p>
              <a [href]="url" target="_blank" rel="noopener noreferrer" translate="no">{{ url }}</a>
            </p>
          }
          <div class="knoepfe">
            @if (d.eintrag.art === 'datei') {
              <button type="button" data-test="oeffnen" (click)="datei(d.eintrag, null)">
                {{ t(d.eintrag.anzeigen ? 'dokumente.anzeigen' : 'dokumente.herunterladen') }}
                <small translate="no"
                  >({{ d.eintrag.dateiname }}, {{ gr(d.eintrag.groesse) }})</small
                >
              </button>
            }
            @if (d.eintrag.pflichtig && !d.eintrag.bestaetigt) {
              <button
                type="button"
                class="primaer"
                data-test="bestaetigen"
                [disabled]="aktion.laeuft()"
                (click)="bestaetigen(d.eintrag.id)"
              >
                {{ t('dokumente.gelesen') }}
              </button>
            }
            <button type="button" data-test="favorit" (click)="favorit(d.eintrag)">
              {{ t(d.eintrag.favorit ? 'dokumente.favorit_weg' : 'dokumente.favorit_an') }}
            </button>
            @if (d.darfVorschlagen && !d.eintrag.redigieren) {
              <button
                type="button"
                (click)="vorschlagen('hinweis', d.eintrag.ordnerId, d.eintrag.id)"
              >
                {{ t('dokumente.hinweis_geben') }}
              </button>
              @if (d.eintrag.art === 'datei') {
                <button
                  type="button"
                  (click)="vorschlagen('version', d.eintrag.ordnerId, d.eintrag.id)"
                >
                  {{ t('dokumente.version_vorschlagen') }}
                </button>
              }
            }
          </div>
          @if (d.eintrag.frist && d.eintrag.pflichtig && !d.eintrag.bestaetigt) {
            <p class="hinweis">
              {{ t('dokumente.frist', { zeit: (d.eintrag.frist | date: 'short') }) }}
            </p>
          }

          @if (d.eintrag.redigieren) {
            <h3>{{ t('dokumente.redaktion') }}</h3>
            <div class="knoepfe">
              <button
                type="button"
                data-test="bearbeiten"
                (click)="bearbeiten(d.eintrag, d.inhalt)"
              >
                {{ t('allgemein.bearbeiten') }}
              </button>
              @if (d.eintrag.art === 'datei') {
                <label class="zeile">
                  <input type="checkbox" name="wes" [(ngModel)]="versionWesentlich" />
                  {{ t('dokumente.wesentlich') }}
                </label>
                <label class="knopf">
                  {{ t('dokumente.neue_version') }}
                  <input
                    type="file"
                    class="unsichtbar"
                    data-test="version"
                    (change)="version(d.eintrag.id, $event)"
                  />
                </label>
              }
              @if (d.eintrag.bestaetigung.pflicht !== 'keine') {
                <button type="button" data-test="stand" (click)="standLaden(d.eintrag.id)">
                  {{ t('dokumente.bestaetigungen') }}
                </button>
              }
              <select
                name="ziel"
                [attr.aria-label]="t('dokumente.verschieben')"
                (change)="verschieben(d.eintrag.id, $event)"
              >
                <option value="">{{ t('dokumente.verschieben') }}</option>
                @for (z of ordnerBaum(); track z.o.id) {
                  @if (z.o.redigieren && z.o.id !== d.eintrag.ordnerId) {
                    <option [value]="z.o.id" translate="no">{{ z.o.name }}</option>
                  }
                }
              </select>
              <button type="button" class="gefahr" (click)="loeschen(d.eintrag.id)">
                {{
                  t(
                    nachfrage() === d.eintrag.id
                      ? 'allgemein.wirklich_loeschen'
                      : 'allgemein.loeschen'
                  )
                }}
              </button>
            </div>
            @if (d.versionen.length) {
              <table class="tabelle" data-test="versionen">
                <tbody>
                  @for (v of d.versionen; track v.id) {
                    <tr>
                      <td>{{ v.nummer }}</td>
                      <td translate="no">{{ v.dateiname }}</td>
                      <td>{{ gr(v.groesse) }}</td>
                      <td>{{ v.erstellt | date: 'short' }}</td>
                      <td translate="no">{{ v.von }}</td>
                      <td>
                        <button type="button" (click)="datei(d.eintrag, v.id)">
                          {{ t('dokumente.herunterladen') }}
                        </button>
                        @if (v.nummer !== d.eintrag.version) {
                          <button type="button" (click)="wiederherstellen(d.eintrag.id, v.id)">
                            {{ t('dokumente.wiederherstellen') }}
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            }
            @if (stand(); as s) {
              <h3>{{ t('dokumente.bestaetigungen') }}</h3>
              <table class="tabelle" data-test="bestaetigungsstand">
                <tbody>
                  @for (p of s.personen; track p.kontoId) {
                    <tr>
                      <td translate="no">{{ p.name }}</td>
                      <td>
                        @if (p.aktuell) {
                          ✔ {{ p.zeit | date: 'short' }}
                        } @else if (p.pflichtig) {
                          <span class="chip warnung">{{ t('dokumente.offen') }}</span>
                        }
                      </td>
                      <td>
                        @if (p.erinnert) {
                          <small
                            >{{ t('dokumente.erinnert') }} {{ p.erinnert | date: 'short' }}</small
                          >
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
              <button type="button" (click)="erinnern(d.eintrag.id)">
                {{ t('dokumente.erinnern') }}
              </button>
            }
          }
        </sw-karte>
      }

      @if (form(); as f) {
        <sw-karte [titel]="t(f.id ? 'dokumente.bearbeiten' : 'dokumente.neu_' + f.art)">
          <form (ngSubmit)="speichern(f)" data-test="eintrag-form">
            <label class="feld">
              {{ t('dokumente.feld.titel') }}
              <input name="titel" required maxlength="150" [(ngModel)]="f.titel" />
            </label>
            <label class="feld">
              {{ t('dokumente.feld.beschreibung') }}
              <textarea
                name="beschr"
                rows="2"
                maxlength="2000"
                [(ngModel)]="f.beschreibung"
              ></textarea>
            </label>
            <label class="feld">
              {{ t('dokumente.feld.schlagwoerter') }}
              <input name="worte" [(ngModel)]="f.schlagwoerter" />
              <small class="hinweis">{{ t('dokumente.schlagwoerter_hinweis') }}</small>
            </label>
            @if (f.art === 'seite') {
              <label class="feld">
                {{ t('dokumente.feld.inhalt') }}
                <textarea name="inhalt" rows="12" [(ngModel)]="f.inhalt"></textarea>
              </label>
            }
            @if (f.art === 'link') {
              <label class="feld">
                {{ t('dokumente.feld.url') }}
                <input name="url" type="url" required [(ngModel)]="f.url" placeholder="https://" />
              </label>
            }
            <label class="feld">
              {{ t('dokumente.ueberpruefen_bis') }}
              <input name="pruef" type="date" [(ngModel)]="f.ueberpruefenBis" />
            </label>
            <label class="feld zeile">
              <input name="aktiv" type="checkbox" [(ngModel)]="f.aktiv" />
              {{ t('dokumente.aktiv') }}
            </label>
            <label class="feld zeile">
              <input name="offline" type="checkbox" [(ngModel)]="f.offline" />
              {{ t('dokumente.offline') }}
            </label>
            <fieldset>
              <legend>{{ t('dokumente.lesebestaetigung') }}</legend>
              <select name="pflicht" [(ngModel)]="f.pflicht">
                @for (p of pflichten; track p) {
                  <option [value]="p">{{ t('dokumente.pflicht.' + p) }}</option>
                }
              </select>
              @if (f.pflicht === 'zielgruppe') {
                @for (g of gruppen(); track g.id) {
                  <label class="zeile">
                    <input
                      type="checkbox"
                      [checked]="f.gruppen.includes(g.id)"
                      (change)="f.gruppen = umschalten(f.gruppen, g.id, !f.gruppen.includes(g.id))"
                    />
                    <span translate="no">{{ g.name }}</span>
                  </label>
                }
              }
              @if (f.pflicht !== 'keine') {
                <label class="feld">
                  {{ t('dokumente.frist_tage') }}
                  <input name="frist" type="number" min="1" max="365" [(ngModel)]="f.fristTage" />
                </label>
                <label class="zeile">
                  <input name="nurwes" type="checkbox" [(ngModel)]="f.nurWesentlich" />
                  {{ t('dokumente.nur_wesentlich') }}
                </label>
              }
            </fieldset>
            @if (f.id) {
              <label class="feld zeile">
                <input name="wesentlich" type="checkbox" [(ngModel)]="f.wesentlich" />
                {{ t('dokumente.wesentlich') }}
              </label>
            }
            <div class="knoepfe">
              <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="form.set(null)">{{ t('allgemein.abbrechen') }}</button>
            </div>
          </form>
        </sw-karte>
      }

      @if (vorschlag(); as v) {
        <sw-karte [titel]="t('dokumente.vorschlag_art.' + v.art)">
          <form (ngSubmit)="vorschlagSenden(v)" data-test="vorschlag-form">
            @if (v.art === 'neu') {
              <label class="feld">
                {{ t('dokumente.feld.titel') }}
                <input name="vtitel" maxlength="150" [(ngModel)]="v.titel" />
              </label>
            }
            <label class="feld">
              {{ t('dokumente.feld.text') }}
              <textarea name="vtext" rows="4" maxlength="4000" [(ngModel)]="v.text"></textarea>
            </label>
            @if (v.art !== 'hinweis') {
              <label class="feld">
                {{ t('dokumente.datei_optional') }}
                <input type="file" (change)="v.datei = gewaehlt($event)" />
              </label>
            }
            <div class="knoepfe">
              <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                {{ t('dokumente.senden') }}
              </button>
              <button type="button" (click)="vorschlag.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
    </section>
  `,
  styles: `
    .spalten {
      display: grid;
      grid-template-columns: minmax(12rem, 18rem) 1fr;
      gap: 1rem;
      margin-top: 1rem;
    }
    @media (max-width: 700px) {
      .spalten {
        grid-template-columns: 1fr;
      }
    }
    .ordner {
      display: flex;
      flex-direction: column;
      align-items: stretch;
    }
    .link {
      background: none;
      border: none;
      text-align: left;
      padding: 0.25rem 0.4rem;
      cursor: pointer;
      color: inherit;
    }
    .link.aktiv {
      background: var(--panel);
      font-weight: 600;
    }
    .liste {
      list-style: none;
      padding: 0;
    }
    .liste li {
      padding: 0.3rem 0;
      border-bottom: 1px solid rgba(0, 0, 0, 0.08);
    }
    .ausschnitt {
      font-size: 0.85rem;
      opacity: 0.8;
    }
    .seite-text {
      white-space: pre-wrap;
      margin: 0.5rem 0;
    }
    .pfad {
      font-size: 0.85rem;
      opacity: 0.7;
    }
    .suche {
      display: flex;
      gap: 0.4rem;
      margin-top: 0.5rem;
    }
    .suche input {
      flex: 1;
    }
    .knopf {
      display: inline-block;
      padding: 0.3rem 0.6rem;
      border: 1px solid currentColor;
      border-radius: 0.3rem;
      cursor: pointer;
    }
    h3 {
      margin: 1rem 0 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Ablage {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly dateien = inject(Dateien);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly umschalten = umschalten;
  protected readonly gr = groesse;
  protected readonly link = sichererLink;
  protected readonly pflichten = ['keine', 'alle', 'zielgruppe'];

  protected readonly ansicht = signal<'ablage' | 'vorschlaege'>('ablage');
  protected readonly ordnerId = signal<string | null>(null);
  protected readonly eintragId = signal<string | null>(null);
  protected readonly treffer = signal<
    | {
        eintragId: string;
        titel: string;
        feld: string;
        ausschnitt: string | null;
        seite: number | string | null;
      }[]
    | null
  >(null);
  protected readonly form = signal<Formular | null>(null);
  protected readonly vorschlag = signal<VorschlagFormular | null>(null);
  protected readonly stand = signal<BestaetigungenDto | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  protected begriff = '';
  protected versionWesentlich = true;

  protected readonly ablage = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(ablageAbfragen, { mandant }),
  });
  protected readonly detail = resource({
    params: () => {
      const id = this.eintragId();
      const mandant = this.kontext.kennung();
      return id && mandant ? { mandant, id } : undefined;
    },
    loader: ({ params }) => this.api.invoke(eintragAbfragen, params),
  });

  protected readonly ordnerBaum = computed(() => baum(this.ablage.value()?.ordner ?? []));
  protected readonly ordner = computed(
    () => this.ablage.value()?.ordner.find((o) => o.id === this.ordnerId()) ?? null,
  );
  protected readonly eintraegeImOrdner = computed(() =>
    (this.ablage.value()?.eintraege ?? [])
      .filter((e) => e.ordnerId === this.ordnerId())
      .sort((a, b) => a.titel.localeCompare(b.titel)),
  );
  protected readonly zuBestaetigen = computed(() =>
    (this.ablage.value()?.eintraege ?? []).filter((e) => e.pflichtig && !e.bestaetigt),
  );
  protected readonly favoriten = computed(() =>
    (this.ablage.value()?.eintraege ?? []).filter((e) => e.favorit),
  );
  protected readonly zuletzt = computed(() => {
    const a = this.ablage.value();
    if (!a) return [];
    const nachId = new Map(a.eintraege.map((e) => [e.id, e]));
    return a.zuletzt.map((id) => nachId.get(id)).filter((e): e is EintragDto => !!e);
  });
  protected readonly neue = computed(() => {
    const grenze = Date.now() - NEU_TAGE * 86_400_000;
    return (this.ablage.value()?.eintraege ?? [])
      .filter((e) => Date.parse(e.geaendert) >= grenze)
      .sort((a, b) => b.geaendert.localeCompare(a.geaendert))
      .slice(0, 10);
  });
  protected readonly mitStandort = computed(() =>
    (this.ablage.value()?.eintraege ?? []).filter((e) => e.standorte.length > 0),
  );
  protected readonly oberste = computed(() =>
    this.ordnerBaum()
      .filter((z) => z.tiefe === 0)
      .map((z) => z.o),
  );
  protected readonly offene = computed(() => Number(this.ablage.value()?.offeneVorschlaege ?? 0));
  protected readonly eingang = computed(
    () =>
      !!this.ablage.value()?.verwalten ||
      (this.ablage.value()?.ordner ?? []).some((o) => o.redigieren),
  );
  protected readonly gruppen = computed(() =>
    (this.kontext.gruppen.value() ?? []).filter((g) => g.aktiv),
  );

  protected zeigen(a: 'ablage' | 'vorschlaege'): void {
    this.ansicht.set(a);
  }

  protected symbol(e: EintragDto): string {
    return e.art === 'link' ? '🔗' : e.art === 'seite' ? '📝' : '📄';
  }

  protected waehlen(id: string | null): void {
    this.ordnerId.set(id);
    this.treffer.set(null);
  }

  protected oeffnen(id: string): void {
    this.eintragId.set(id);
    this.stand.set(null);
    this.form.set(null);
    this.nachfrage.set(null);
    // «zuletzt geöffnet» kommt mit der nächsten Abfrage
    setTimeout(() => this.ablage.reload(), 500);
  }

  protected async suchen(): Promise<void> {
    const begriff = this.begriff.trim();
    if (!begriff) {
      this.treffer.set(null);
      return;
    }
    await this.aktion.ausfuehren(null, async () =>
      this.treffer.set(
        await this.api.invoke(ablageSuchen, { mandant: this.kontext.kennung(), begriff }),
      ),
    );
  }

  protected neu(ordnerId: string, art: string): void {
    this.eintragId.set(null);
    this.form.set({
      id: null,
      ordnerId,
      art,
      titel: '',
      beschreibung: '',
      schlagwoerter: '',
      inhalt: '',
      url: '',
      aktiv: true,
      offline: false,
      ueberpruefenBis: '',
      pflicht: 'keine',
      gruppen: [],
      fristTage: null,
      nurWesentlich: false,
      wesentlich: true,
      einsatztypen: [],
      standorte: [],
    });
  }

  protected bearbeiten(e: EintragDto, inhalt: string | null): void {
    this.form.set({
      id: e.id,
      ordnerId: e.ordnerId,
      art: e.art,
      titel: e.titel,
      beschreibung: e.beschreibung,
      schlagwoerter: e.schlagwoerter.join(', '),
      inhalt: inhalt ?? '',
      url: e.url ?? '',
      aktiv: e.aktiv,
      offline: e.offline,
      ueberpruefenBis: e.ueberpruefenBis ?? '',
      pflicht: e.bestaetigung.pflicht,
      gruppen: [...e.bestaetigung.zielgruppe.gruppen],
      fristTage: e.bestaetigung.fristTage === null ? null : Number(e.bestaetigung.fristTage),
      nurWesentlich: e.bestaetigung.nurWesentlich,
      wesentlich: false,
      einsatztypen: [...e.einsatztypen],
      standorte: [...e.standorte],
    });
  }

  protected async speichern(f: Formular): Promise<void> {
    const body: EintragAnfrage = {
      ordnerId: f.ordnerId,
      art: f.art,
      titel: f.titel,
      beschreibung: leer(f.beschreibung),
      schlagwoerter: f.schlagwoerter
        .split(',')
        .map((w) => w.trim())
        .filter((w) => w),
      ueberpruefenBis: f.ueberpruefenBis || null,
      aktiv: f.aktiv,
      einsatztypen: f.einsatztypen,
      standorte: f.standorte,
      inhalt: f.art === 'seite' ? f.inhalt : null,
      url: f.art === 'link' ? leer(f.url) : null,
      offline: f.offline,
      bestaetigung: {
        pflicht: f.pflicht,
        zielgruppe: { alle: false, gruppen: f.gruppen, rollen: [] },
        fristTage: f.pflicht === 'keine' || !f.fristTage ? null : Number(f.fristTage),
        nurWesentlich: f.nurWesentlich,
      },
      wesentlich: f.wesentlich,
    };
    const mandant = this.kontext.kennung();
    let id = f.id;
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', async () => {
      const e = f.id
        ? await this.api.invoke(eintragAendern, { mandant, id: f.id, body })
        : await this.api.invoke(eintragAnlegen, { mandant, body });
      id = e.id;
    });
    if (ok) {
      this.form.set(null);
      this.ablage.reload();
      this.eintragId.set(id);
      this.detail.reload();
    }
  }

  protected async hochladen(ordnerId: string, ereignis: Event): Promise<void> {
    const datei = this.gewaehlt(ereignis);
    if (!datei) return;
    let id: string | null = null;
    const ok = await this.aktion.ausfuehren('dokumente.hochgeladen', async () => {
      id = (await this.dateien.hochladen(this.kontext.kennung(), ordnerId, datei)).id;
    });
    if (ok) {
      this.ablage.reload();
      this.eintragId.set(id);
    }
  }

  protected async version(id: string, ereignis: Event): Promise<void> {
    const datei = this.gewaehlt(ereignis);
    if (!datei) return;
    if (
      await this.aktion.ausfuehren('dokumente.hochgeladen', () =>
        this.dateien.version(this.kontext.kennung(), id, datei, this.versionWesentlich),
      )
    ) {
      this.ablage.reload();
      this.detail.reload();
    }
  }

  protected async datei(e: EintragDto, versionId: string | null): Promise<void> {
    const pfad = `dokumente/eintraege/${e.id}/datei${versionId ? '?version=' + versionId : ''}`;
    await this.aktion.ausfuehren(null, () =>
      this.dateien.oeffnen(
        this.kontext.kennung(),
        pfad,
        e.dateiname ?? 'datei',
        e.anzeigen && !versionId,
      ),
    );
  }

  protected async wiederherstellen(id: string, versionId: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('dokumente.wiederhergestellt', () =>
        this.api.invoke(versionWiederherstellen, {
          mandant: this.kontext.kennung(),
          id,
          versionId,
        }),
      )
    ) {
      this.ablage.reload();
      this.detail.reload();
    }
  }

  protected async bestaetigen(id: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('dokumente.bestaetigt', () =>
        this.api.invoke(eintragBestaetigen, { mandant: this.kontext.kennung(), id }),
      )
    ) {
      this.ablage.reload();
      this.detail.reload();
    }
  }

  protected async favorit(e: EintragDto): Promise<void> {
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren(null, () =>
        e.favorit
          ? this.api.invoke(favoritEntfernen, { mandant, id: e.id })
          : this.api.invoke(favoritSetzen, { mandant, id: e.id }),
      )
    ) {
      this.ablage.reload();
      this.detail.reload();
    }
  }

  protected async verschieben(id: string, ereignis: Event): Promise<void> {
    const ziel = (ereignis.target as HTMLSelectElement).value;
    if (!ziel) return;
    if (
      await this.aktion.ausfuehren('dokumente.verschoben', () =>
        this.api.invoke(eintragVerschieben, {
          mandant: this.kontext.kennung(),
          id,
          body: { ziel, reihenfolge: 0 },
        }),
      )
    ) {
      this.ablage.reload();
      this.detail.reload();
    }
  }

  protected async loeschen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('dokumente.geloescht', () =>
        this.api.invoke(eintragLoeschen, { mandant: this.kontext.kennung(), id }),
      )
    ) {
      this.eintragId.set(null);
      this.ablage.reload();
    }
  }

  protected async standLaden(id: string): Promise<void> {
    await this.aktion.ausfuehren(null, async () =>
      this.stand.set(
        await this.api.invoke(bestaetigungenAbfragen, { mandant: this.kontext.kennung(), id }),
      ),
    );
  }

  protected async erinnern(id: string): Promise<void> {
    await this.aktion.ausfuehren('dokumente.erinnerung_gesendet', async () =>
      this.stand.set(
        await this.api.invoke(bestaetigungErinnern, { mandant: this.kontext.kennung(), id }),
      ),
    );
  }

  protected vorschlagen(art: string, ordnerId: string, eintragId: string | null): void {
    this.form.set(null);
    this.vorschlag.set({ art, ordnerId, eintragId, titel: '', text: '', datei: null });
  }

  protected async vorschlagSenden(v: VorschlagFormular): Promise<void> {
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren('dokumente.vorschlag_gesendet', async () => {
        const neu = await this.api.invoke(vorschlagSenden, {
          mandant,
          body: {
            art: v.art,
            ordnerId: v.ordnerId,
            eintragId: v.eintragId,
            titel: leer(v.titel),
            text: leer(v.text),
          },
        });
        if (v.datei) {
          await this.dateien.vorschlag(mandant, neu.id, v.datei);
        }
      })
    ) {
      this.vorschlag.set(null);
    }
  }

  protected gewaehlt(ereignis: Event): File | null {
    const eingabe = ereignis.target as HTMLInputElement;
    const datei = eingabe.files?.[0] ?? null;
    eingabe.value = '';
    return datei;
  }
}
