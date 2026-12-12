import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  output,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { RettlingDto } from '../../core/api/generiert/models/rettling-dto';
import { aufzeichnungSteuern } from '../../core/api/generiert/fn/einsatz/aufzeichnung-steuern';
import { beitrittErlauben } from '../../core/api/generiert/fn/einsatz/beitritt-erlauben';
import { einsatzAnnehmen } from '../../core/api/generiert/fn/einsatz/einsatz-annehmen';
import { einsatzAustreten } from '../../core/api/generiert/fn/einsatz/einsatz-austreten';
import { einsatzBeenden } from '../../core/api/generiert/fn/einsatz/einsatz-beenden';
import { einsatzkraftEntfernen } from '../../core/api/generiert/fn/einsatz/einsatzkraft-entfernen';
import { einsatzlogAbfragen } from '../../core/api/generiert/fn/einsatz/einsatzlog-abfragen';
import { externeEntfernen } from '../../core/api/generiert/fn/einsatz/externe-entfernen';
import { externeErfassen } from '../../core/api/generiert/fn/einsatz/externe-erfassen';
import { fundortSetzen } from '../../core/api/generiert/fn/einsatz/fundort-setzen';
import { gerettetSetzen } from '../../core/api/generiert/fn/einsatz/gerettet-setzen';
import { lageAbfragen } from '../../core/api/generiert/fn/einsatz/lage-abfragen';
import { nachbieten } from '../../core/api/generiert/fn/einsatz/nachbieten';
import { nachrichtSenden } from '../../core/api/generiert/fn/einsatz/nachricht-senden';
import { nachrichtenGelesen } from '../../core/api/generiert/fn/einsatz/nachrichten-gelesen';
import { rettlingEntfernen } from '../../core/api/generiert/fn/einsatz/rettling-entfernen';
import { rettlingErfassen } from '../../core/api/generiert/fn/einsatz/rettling-erfassen';
import { standortMelden } from '../../core/api/generiert/fn/einsatz/standort-melden';
import { statusSetzen } from '../../core/api/generiert/fn/einsatz/status-setzen';
import { zielSetzen } from '../../core/api/generiert/fn/einsatz/ziel-setzen';
import { EinsatzkraftDto } from '../../core/api/generiert/models/einsatzkraft-dto';
import { spezialrolleSetzen } from '../../core/api/generiert/fn/einsatz/spezialrolle-setzen';
import { vorlagenExterneAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/vorlagen-externe-abfragen';
import { aufgebotOptionenAbfragen } from '../../core/api/generiert/fn/einsatz/aufgebot-optionen-abfragen';
import { EinsatzlogDto } from '../../core/api/generiert/models/einsatzlog-dto';
import { einsatzUnwetterAbfragen } from '../../core/api/generiert/fn/sicherheit/einsatz-unwetter-abfragen';
import { neuLaden } from '../../core/echtzeit/neu-laden';
import { Unwetter } from '../umwelt/unwetter';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { PartnerAufgebot, PartnerWahl, partnerAuswahl } from './partner-aufgebot';
import { gemeinsamSchreiben } from '../../core/api/generiert/fn/einsatz/gemeinsam-schreiben';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';
import { telLink } from './telefon';
import { WasserzeitChip } from '../sicherheit/sicherheitsstand';

/** Teile der Einsatzansicht, die die Lagekarte als eigene Seitenfenster zeigt. */
export type EinsatzTeil = 'alles' | 'kraefte' | 'rettlinge' | 'nachrichten';

/** Reihenfolge der Gruppen im Fenster «Rettlinge» (RE-03). */
export const RETTLING_STAENDE = ['Vermisst', 'StandortBekannt', 'Gerettet'] as const;
const RETTLINGE_ZU = 'sw_rettlinge_zu';

/** Rettlinge nach Stand gruppiert: Vermisst → Standort bekannt → Gerettet; leere Gruppen fallen weg. */
export function rettlingeNachStand(
  liste: RettlingDto[],
): { stand: string; liste: RettlingDto[] }[] {
  return RETTLING_STAENDE.map((stand) => ({
    stand,
    liste: liste.filter((r) => r.stand === stand),
  })).filter((g) => g.liste.length > 0);
}

function gemerkteListe(k: string): string[] {
  try {
    const w: unknown = JSON.parse(localStorage.getItem(k) ?? '[]');
    return Array.isArray(w) ? w.filter((x): x is string => typeof x === 'string') : [];
  } catch {
    return [];
  }
}

/** Einsatzansicht ohne Karte (EI-05…EI-40, NA, RE, EX): Lage, Annahme, Nachrichten, Rettlinge, Externe und Log. */
/** Werte eines Logeintrags für die Übersetzung; Schlüssel (Kälteschutz, Grund) werden übersetzt. */
export function logWerte(
  z: Pick<EinsatzlogDto, 'daten'>,
  t: (schluessel: string) => string,
): Record<string, string> {
  const w: Record<string, string> = { ...z.daten };
  if (w['kaelteschutz']) {
    w['kaelteschutz'] = t('sicherheit.schutz.' + w['kaelteschutz']);
  }
  if (w['grund']) {
    w['grund'] = t('sicherheit.grund.' + w['grund']);
  }
  if (w['aktion']) {
    w['aktion'] = t('aufzeichnung.aktion_' + w['aktion']);
  }
  if (w['stufe']) {
    w['stufe'] = t('anonymisierung.stufe_' + w['stufe']);
  }
  if (w['wie']) {
    w['wie'] = t('anonymisierung.wie_' + w['wie']);
  }
  return w;
}

@Component({
  selector: 'sw-einsatz',
  imports: [
    TranslocoDirective,
    FormsModule,
    DatePipe,
    RouterLink,
    Karte,
    Meldung,
    PartnerAufgebot,
    Unwetter,
  ],
  template: `
    <section *transloco="let t">
      @if (alles()) {
        <a routerLink="..">← {{ t('einsatz.titel') }}</a>
      }
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (lage.error()) {
        <sw-meldung>{{ t(fehler(lage.error())) }}</sw-meldung>
      }
      @if (lage.value(); as l) {
        @let e = l.einsatz;
        @let ich = l.ich;
        @let offen = !e.beendet;
        @if (alles()) {
          <h2>
            <span class="punkt" [style.background]="farbe(e.typfarbe)"></span>
            <span translate="no">{{ e.typname }}</span>
            @if (e.beendet) {
              <span class="chip">{{ t('einsatz.beendet') }}</span>
            }
            @if (e.aufzeichnung !== 'Aus') {
              <span class="chip aufzeichnung" data-test="aufzeichnung-stand">{{
                t('aufzeichnung.stand_' + e.aufzeichnung)
              }}</span>
            }
          </h2>
          <p translate="no" data-test="einsatz-meldung">{{ e.meldung }}</p>
          <p class="hinweis">
            {{ t('einsatz.alarmiert_von', { name: e.gestartetVonName }) }} ·
            {{ e.alarmzeit | date: 'dd.MM.yyyy HH:mm' }}
          </p>

          @if (offen) {
            <sw-karte [titel]="t('einsatz.teilnahme')">
              @if (ich.andererEinsatzId && !ich.teilnehmend) {
                <p class="hinweis">
                  {{ t('einsatz.anderer_einsatz') }}
                  <a [routerLink]="['..', ich.andererEinsatzId]">{{ t('alarm.oeffnen') }}</a>
                </p>
              }
              <div class="knoepfe" data-test="einrueckoptionen">
                @for (o of aktiveOptionen(); track o.id) {
                  <button
                    type="button"
                    [class.haupt]="ich.einrueckoptionId === o.id"
                    [disabled]="aktion.laeuft() || ich.einrueckoptionId === o.id"
                    (click)="annehmen(o.id, !!ich.andererEinsatzId && !ich.teilnehmend)"
                    translate="no"
                  >
                    {{ o.name }}
                  </button>
                }
                @if (ich.teilnehmend) {
                  <button type="button" class="gefahr" (click)="austreten()" data-test="austreten">
                    {{
                      t(
                        nachfrage() === 'austreten'
                          ? 'einsatz.wirklich_austreten'
                          : 'einsatz.austreten'
                      )
                    }}
                  </button>
                }
              </div>
            </sw-karte>
          }

          @if (hat('meteo') && unwetter.value(); as u) {
            @if (u.betroffen.length || !u.erreichbar) {
              <sw-karte [titel]="t('unwetter.titel')" data-test="unwetter-karte">
                <sw-unwetter [daten]="u" />
              </sw-karte>
            }
          }

          @if (offen && hat('status') && ich.teilnehmend && meinEintrag(); as mk) {
            <sw-karte [titel]="t('status.mein')" data-test="mein-status">
              <p>
                <span class="punkt" [style.background]="statusFarbe(mk.status)"></span>
                <strong translate="no">{{ statusName(mk.status) }}</strong>
                @if (mk.ziel && mk.ziel.art !== 'keins') {
                  · {{ t('status.ziel') }}:
                  <span translate="no">{{ zielName(mk.ziel) }}</span>
                }
                @if (etaMinuten(mk); as m) {
                  · <span data-test="mein-eta">{{ t('status.eta', { min: m }) }}</span>
                }
              </p>
              <div class="knoepfe" data-test="status-knoepfe">
                @for (s of l.status ?? []; track s.code) {
                  <button
                    type="button"
                    [class.haupt]="mk.status === s.code"
                    [disabled]="aktion.laeuft() || mk.status === s.code"
                    (click)="statusWaehlen(null, s.code)"
                    translate="no"
                  >
                    <span class="punkt" [style.background]="farbe(s.farbe)"></span>{{ s.name }}
                  </button>
                }
              </div>
              <div class="knoepfe">
                <label class="zeile">
                  {{ t('status.eintreffen_in') }}
                  <input
                    type="number"
                    min="0"
                    max="600"
                    [(ngModel)]="etaEingabe"
                    [attr.aria-label]="t('status.minuten')"
                    data-test="eta-eingabe"
                  />
                  {{ t('status.minuten') }}
                </label>
                <button
                  type="button"
                  [disabled]="aktion.laeuft() || etaEingabe === null"
                  (click)="etaMelden()"
                >
                  {{ t('status.melden') }}
                </button>
                @if (mk.ziel && mk.ziel.art !== 'keins') {
                  <button
                    type="button"
                    (click)="zielWaehlen(null, 'keins')"
                    data-test="ziel-entfernen"
                  >
                    {{ t('status.ziel_entfernen') }}
                  </button>
                }
              </div>
            </sw-karte>
          }
        }
        @if (zeigt('kraefte')) {
          <sw-karte [titel]="t('einsatz.einsatzkraefte', { n: l.einsatzkraefte.length })">
            @if (hat('status')) {
              <label class="feld zeile">
                {{ t('status.gruppieren') }}
                <select [(ngModel)]="gruppierung" data-test="gruppierung">
                  <option value="keine">{{ t('status.gruppe_keine') }}</option>
                  <option value="rolle">{{ t('status.gruppe_rolle') }}</option>
                  <option value="status">{{ t('status.gruppe_status') }}</option>
                </select>
              </label>
              <p class="hinweis" data-test="verfuegbar">
                {{ t('status.verfuegbar', { n: verfuegbare(), von: l.einsatzkraefte.length }) }}
              </p>
            }
            <div class="tabelle">
              <table class="liste" data-test="einsatzkraefte">
                <tbody>
                  @for (g of gruppen(); track g.titel) {
                    @if (g.titel) {
                      <tr>
                        <th colspan="5">
                          <span translate="no">{{ g.titel }}</span> ({{ g.kraefte.length }})
                        </th>
                      </tr>
                    }
                    @for (k of g.kraefte; track k.kontoId) {
                      <tr>
                        <td>
                          @if (hat('status') && k.status) {
                            <span
                              class="punkt"
                              [style.background]="statusFarbe(k.status)"
                              [attr.title]="statusName(k.status)"
                            ></span>
                          }
                          <span translate="no">{{ k.name }}</span>
                          @if (k.leitung) {
                            <span class="chip">{{ t('einsatz.leitung') }}</span>
                          }
                          @if (wasserzeiten()?.get(k.kontoId); as wz) {
                            <span
                              class="chip"
                              [class.warnung]="wz.stufe === 1"
                              [class.schlecht]="wz.stufe === 2"
                              data-test="wasserzeit-chip"
                              [title]="t('sicherheit.wasserzeit')"
                              >💧 {{ wz.text }}</span
                            >
                          }
                          @if (k.telefon) {
                            <br /><span class="hinweis" translate="no">{{ k.telefon }}</span>
                            @if (l.anrufen && telLink(k.telefon); as href) {
                              <a class="knopf" [href]="href" data-test="anrufen">{{
                                t('direktanruf.knopf')
                              }}</a>
                            }
                          }
                        </td>
                        <td translate="no">{{ optionName(k.einrueckoptionId) }}</td>
                        <td>
                          @if (ich.leitung && offen) {
                            <select
                              [ngModel]="k.spezialrolleId ?? null"
                              (ngModelChange)="rolle(k.kontoId, $event)"
                              [attr.aria-label]="t('einsatz.rolle')"
                            >
                              <option [ngValue]="null">{{ t('einsatz.ohne_rolle') }}</option>
                              @for (r of l.spezialrollen; track r.id) {
                                @if (r.aktiv || r.id === k.spezialrolleId) {
                                  <option [ngValue]="r.id" translate="no">{{ r.name }}</option>
                                }
                              }
                            </select>
                          } @else {
                            <span translate="no">{{ rollenName(k.spezialrolleId) }}</span>
                          }
                        </td>
                        <td>
                          @if (hat('status') && k.status) {
                            @if (ich.leitung && offen) {
                              <select
                                [ngModel]="k.status"
                                (ngModelChange)="statusWaehlen(k.kontoId, $event)"
                                [attr.aria-label]="t('status.titel')"
                                data-test="status-leitung"
                              >
                                @for (s of l.status ?? []; track s.code) {
                                  <option [value]="s.code" translate="no">{{ s.name }}</option>
                                }
                              </select>
                              <select
                                [ngModel]="k.ziel?.art ?? 'keins'"
                                (ngModelChange)="zielWaehlen(k.kontoId, $event)"
                                [attr.aria-label]="t('status.ziel')"
                              >
                                @for (a of zielarten; track a) {
                                  <option [value]="a">
                                    {{ t('statuseinstellungen.zielart.' + a) }}
                                  </option>
                                }
                                @if (k.ziel && !zielarten.includes(k.ziel.art)) {
                                  <option [value]="k.ziel.art" translate="no">
                                    {{ zielName(k.ziel) }}
                                  </option>
                                }
                              </select>
                            } @else {
                              <small translate="no">{{ statusName(k.status) }}</small>
                              @if (k.ziel && k.ziel.art !== 'keins') {
                                <small>
                                  → <span translate="no">{{ zielName(k.ziel) }}</span></small
                                >
                              }
                            }
                            @if (etaMinuten(k); as m) {
                              <small class="hinweis" data-test="eta">{{
                                t('status.eta', { min: m })
                              }}</small>
                            }
                          }
                          @if (k.standortZeit) {
                            <small class="hinweis">{{
                              t('einsatz.standort_von', { zeit: (k.standortZeit | date: 'HH:mm') })
                            }}</small>
                          }
                        </td>
                        <td>
                          @if (ich.leitung && offen) {
                            <button type="button" class="gefahr" (click)="entfernen(k.kontoId)">
                              {{
                                t(
                                  nachfrage() === k.kontoId
                                    ? 'allgemein.wirklich_loeschen'
                                    : 'einsatz.entfernen'
                                )
                              }}
                            </button>
                          }
                        </td>
                      </tr>
                    }
                  } @empty {
                    <tr>
                      <td class="hinweis">{{ t('einsatz.keine_einsatzkraefte') }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </sw-karte>
        }

        @if (zeigt('nachrichten') && hat('msg') && ich.nachrichtenLesen) {
          <sw-karte [titel]="t('einsatz.nachrichten', { n: ungelesen() })">
            <ul class="nachrichten" data-test="nachrichten">
              @for (n of l.nachrichten; track n.id) {
                <li [class.an-mich]="n.anMich">
                  <small class="hinweis">
                    <span translate="no">{{ n.name }}</span> · {{ n.zeit | date: 'HH:mm' }}
                    @if (n.empfaenger.length > 0) {
                      → <span translate="no">{{ namenListe(n.empfaenger) }}</span>
                    }
                  </small>
                  <div translate="no">{{ n.text }}</div>
                </li>
              } @empty {
                <li class="hinweis">{{ t('einsatz.keine_nachrichten') }}</li>
              }
            </ul>
            @if (ich.nachrichtenSenden && offen) {
              <form (ngSubmit)="senden()" data-test="nachricht-form">
                <label class="feld">
                  {{ t('einsatz.nachricht') }}
                  <textarea
                    name="text"
                    [(ngModel)]="nachricht"
                    required
                    maxlength="2000"
                  ></textarea>
                </label>
                <details>
                  <summary>{{ t('einsatz.empfaenger', { n: empfaenger().size }) }}</summary>
                  @for (k of l.einsatzkraefte; track k.kontoId) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="empfaenger().has(k.kontoId)"
                        (change)="empfaengerUmschalten(k.kontoId)"
                      />
                      <span translate="no">{{ k.name }}</span>
                    </label>
                  }
                  <small class="hinweis">{{ t('einsatz.empfaenger_hinweis') }}</small>
                </details>
                <div class="knoepfe">
                  <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                    {{ t('einsatz.senden') }}
                  </button>
                </div>
              </form>
            }
          </sw-karte>
        }

        @if (alles() && l.gemeinsam; as g) {
          <sw-karte [titel]="t('foederation.gemeinsam_titel')">
            <div data-test="gemeinsam">
              <p class="hinweis">
                {{
                  t(
                    g.gastgeber
                      ? 'foederation.gemeinsam_gastgeber'
                      : 'foederation.gemeinsam_mitglied'
                  )
                }}
                @if (g.beendet) {
                  · {{ t('foederation.gemeinsam_beendet') }}
                }
              </p>
              <ul class="liste-einfach" data-test="gemeinsam-organisationen">
                @for (o of g.organisationen; track o.name) {
                  <li>
                    <b translate="no">{{ o.name }}</b>
                    @if (o.gastgeber) {
                      <small class="hinweis">{{ t('foederation.gastgeber') }}</small>
                    }
                    @if (o.beendet) {
                      <small class="hinweis">{{ t('foederation.org_beendet') }}</small>
                    }
                    @if (o.fehler) {
                      <small class="hinweis">{{ t('fehler.' + o.fehler) }}</small>
                    }
                  </li>
                }
              </ul>
              @if (hat('msg')) {
                <h3>{{ t('foederation.kanal') }}</h3>
                <ul class="nachrichten" data-test="gemeinsam-nachrichten">
                  @for (n of g.nachrichten; track n.id) {
                    <li [class.an-mich]="n.eigene">
                      <small class="hinweis">
                        <span translate="no">{{ n.name }} ({{ n.organisation }})</span> ·
                        {{ n.zeit | date: 'HH:mm' }}
                      </small>
                      <div translate="no">{{ n.text }}</div>
                    </li>
                  } @empty {
                    <li class="hinweis">{{ t('einsatz.keine_nachrichten') }}</li>
                  }
                </ul>
                @if (g.darfSchreiben && offen && !g.beendet) {
                  <form (ngSubmit)="gemeinsamSenden()" data-test="gemeinsam-form">
                    <label class="feld">
                      {{ t('foederation.kanal_nachricht') }}
                      <textarea
                        name="gemeinsamText"
                        [(ngModel)]="gemeinsamText"
                        required
                        maxlength="2000"
                      ></textarea>
                    </label>
                    <div class="knoepfe">
                      <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                        {{ t('einsatz.senden') }}
                      </button>
                    </div>
                  </form>
                }
              }
            </div>
          </sw-karte>
        }

        @if (zeigt('rettlinge') && hat('res')) {
          <sw-karte [titel]="t('einsatz.rettlinge')">
            @for (g of rettlingGruppen(); track g.stand) {
              <details
                class="rettlinge"
                [open]="!zu().has(g.stand)"
                (toggle)="zuklappen(g.stand, $event)"
                [attr.data-test]="'rettlinge-' + g.stand"
              >
                <summary>{{ t('einsatz.rettlinge_' + g.stand) }} ({{ g.liste.length }})</summary>
                <ul class="liste-einfach" data-test="rettlinge">
                  @for (r of g.liste; track r.id) {
                    <li>
                      <strong>#{{ r.nummer }}</strong>
                      <span translate="no">{{ r.name }}</span>
                      <small class="hinweis" translate="no">{{ r.beschreibung }}</small>
                      <div class="zeile knopfzeile">
                        @if (aufKarte() && ich.teilnehmend && offen) {
                          <button
                            type="button"
                            data-test="rettling-fundort"
                            (click)="fundort.emit(r.id)"
                          >
                            {{ t('einsatz.rettling_fundort') }}
                          </button>
                        }
                        @if (aufKarte() && ich.teilnehmend && offen && r.breite !== null) {
                          <button
                            type="button"
                            data-test="rettling-fundort-weg"
                            (click)="fundortWeg(r.id)"
                          >
                            {{ t('einsatz.rettling_fundort_weg') }}
                          </button>
                        }
                        @if (ich.teilnehmend && offen) {
                          <button type="button" (click)="gerettet(r.id, !r.gerettet)">
                            {{ t(r.gerettet ? 'einsatz.als_vermisst' : 'einsatz.als_gerettet') }}
                          </button>
                        }
                        @if (aufKarte() && ich.teilnehmend && offen && !r.gerettet) {
                          <button
                            type="button"
                            data-test="rettling-pls"
                            (click)="suchgebiet.emit(r.id)"
                          >
                            {{ t('einsatz.rettling_suchgebiet') }}
                          </button>
                        }
                        @if (aufKarte() && r.breite !== null) {
                          <button
                            type="button"
                            data-test="rettling-zeigen"
                            (click)="zeigen.emit(r.id)"
                          >
                            {{ t('einsatz.zeigen') }}
                          </button>
                          @if (navigation(); as n) {
                            <a
                              class="navi"
                              target="_blank"
                              rel="noopener"
                              [href]="n(r)"
                              data-test="rettling-navi"
                              >🧭</a
                            >
                          }
                        }
                        @if (ich.leitung && ich.teilnehmend && offen) {
                          <button type="button" class="gefahr" (click)="rettlingWeg(r.id)">
                            {{
                              t(
                                nachfrage() === r.id
                                  ? 'allgemein.wirklich_loeschen'
                                  : 'allgemein.loeschen'
                              )
                            }}
                          </button>
                        }
                      </div>
                    </li>
                  }
                </ul>
              </details>
            } @empty {
              <p class="hinweis">{{ t('einsatz.keine_rettlinge') }}</p>
            }
            @if (ich.teilnehmend && offen) {
              <form class="zeile" (ngSubmit)="rettling()" data-test="rettling-form">
                <input
                  name="rname"
                  [(ngModel)]="rettlingName"
                  maxlength="80"
                  [placeholder]="t('einsatz.name')"
                />
                <input
                  name="rbeschreibung"
                  [(ngModel)]="rettlingBeschreibung"
                  maxlength="500"
                  [placeholder]="t('einsatz.beschreibung')"
                />
                <button type="submit" [disabled]="aktion.laeuft()">
                  {{ t('einsatz.rettling_neu') }}
                </button>
              </form>
            }
          </sw-karte>
        }

        @if (zeigt('kraefte') && hat('ext')) {
          <sw-karte [titel]="t('einsatz.externe')">
            <ul class="liste-einfach" data-test="externe">
              @for (x of l.externe; track x.id) {
                <li>
                  <span class="punkt" [style.background]="farbe(x.farbe)"></span>
                  <span translate="no">{{ x.name }}</span>
                  @if (x.kuerzel) {
                    <span class="chip" translate="no">{{ x.kuerzel }}</span>
                  }
                  <small class="hinweis" translate="no">{{ x.beschreibung }}</small>
                  @if (ich.leitung && offen) {
                    <button type="button" class="gefahr" (click)="externeWeg(x.id)">
                      {{
                        t(
                          nachfrage() === x.id
                            ? 'allgemein.wirklich_loeschen'
                            : 'allgemein.loeschen'
                        )
                      }}
                    </button>
                  }
                </li>
              } @empty {
                <li class="hinweis">{{ t('einsatz.keine_externen') }}</li>
              }
            </ul>
            @if (ich.leitung && offen) {
              <form class="zeile" (ngSubmit)="externe()" data-test="externe-form">
                <select name="vorlage" [(ngModel)]="externeVorlage">
                  <option [ngValue]="null">{{ t('einsatz.ohne_vorlage') }}</option>
                  @for (v of vorlagen.value() ?? []; track v.id) {
                    @if (v.aktiv) {
                      <option [ngValue]="v.id" translate="no">{{ v.name }}</option>
                    }
                  }
                </select>
                <input
                  name="xname"
                  [(ngModel)]="externeName"
                  maxlength="80"
                  [placeholder]="t('einsatz.name')"
                />
                <button type="submit" [disabled]="aktion.laeuft()">
                  {{ t('einsatz.externe_neu') }}
                </button>
              </form>
            }
          </sw-karte>
        }

        @if (alles()) {
          @if (ich.leitung && offen) {
            <sw-karte [titel]="t('einsatz.leitung_titel')">
              <div class="knoepfe">
                <label class="zeile">
                  <input
                    type="checkbox"
                    [checked]="e.beitrittFuerAlle"
                    (change)="beitritt(!e.beitrittFuerAlle)"
                    data-test="beitritt"
                  />
                  {{ t('einsatz.beitritt_alle') }}
                </label>
              </div>
              @if (aufgebot.value(); as o) {
                <details>
                  <summary>{{ t('einsatz.nachbieten') }}</summary>
                  @if (o.alleErlaubt) {
                    <label class="zeile">
                      <input type="checkbox" [(ngModel)]="nachAlle" />
                      {{ t('einsatz.alle') }}
                    </label>
                  }
                  @for (g of o.gruppen; track g.id) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="nachGruppen.has(g.id)"
                        (change)="umschalten(nachGruppen, g.id)"
                      />
                      <span class="punkt" [style.background]="farbe(g.farbe)"></span>
                      <span translate="no">{{ g.name }}</span>
                    </label>
                  }
                  @for (p of o.personen; track p.kontoId) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="nachPersonen.has(p.kontoId)"
                        (change)="umschalten(nachPersonen, p.kontoId)"
                      />
                      <span translate="no">{{ p.name }}</span>
                    </label>
                  }
                  <sw-partner-aufgebot [typId]="e.einsatztypId" [wahl]="nachPartner" />
                  <button
                    type="button"
                    [disabled]="aktion.laeuft()"
                    (click)="nachbieten()"
                    data-test="nachbieten"
                  >
                    {{ t('einsatz.nachbieten') }}
                  </button>
                </details>
              }
              <div class="knoepfe" data-test="aufzeichnung">
                <span>{{ t('aufzeichnung.titel') }}:</span>
                @if (e.aufzeichnung === 'Aus') {
                  <button type="button" (click)="aufzeichnen('start')">
                    {{ t('aufzeichnung.start') }}
                  </button>
                } @else {
                  @if (e.aufzeichnung === 'Laeuft') {
                    <button type="button" (click)="aufzeichnen('pause')">
                      {{ t('aufzeichnung.pause') }}
                    </button>
                  } @else {
                    <button type="button" (click)="aufzeichnen('fortsetzen')">
                      {{ t('aufzeichnung.fortsetzen') }}
                    </button>
                  }
                  <button type="button" (click)="aufzeichnen('stopp')">
                    {{ t('aufzeichnung.stopp') }}
                  </button>
                }
              </div>
              <div class="knoepfe">
                <button type="button" class="gefahr" (click)="beenden()" data-test="beenden">
                  {{
                    t(nachfrage() === 'beenden' ? 'einsatz.wirklich_beenden' : 'einsatz.beenden')
                  }}
                </button>
              </div>
            </sw-karte>
          }

          @if (log.value()) {
            <sw-karte [titel]="t('einsatz.log')">
              <p class="knoepfe">
                <button type="button" (click)="logGross.set(true)" data-test="log-gross">
                  {{ t('einsatz.log_gross') }}
                </button>
              </p>
              @if (logGross()) {
                <div
                  class="log-gross"
                  role="dialog"
                  [attr.aria-label]="t('einsatz.log')"
                  data-test="log-gross-ansicht"
                  (keydown.escape)="logGross.set(false)"
                >
                  <header>
                    <b translate="no">{{ e.meldung }}</b>
                    <button type="button" (click)="logGross.set(false)" data-test="log-gross-zu">
                      {{ t('allgemein.schliessen') }}
                    </button>
                  </header>
                  <ul>
                    @for (z of logNeusteZuerst(); track z.id) {
                      <li [class.nachricht]="z.art === 'nachricht'">
                        <span class="zeit">{{ z.zeit | date: 'HH:mm' }}</span>
                        <span translate="no">{{ z.person }}</span>
                        {{ t('einsatzlog.' + z.art, werte(z)) }}
                      </li>
                    }
                  </ul>
                </div>
              }
              <ul class="liste-einfach" data-test="einsatzlog">
                @for (z of log.value() ?? []; track z.id) {
                  <li>
                    <small class="hinweis">{{ z.zeit | date: 'dd.MM. HH:mm' }}</small>
                    <span translate="no">{{ z.person }}</span>
                    {{ t('einsatzlog.' + z.art, werte(z)) }}
                  </li>
                }
              </ul>
            </sw-karte>
          }
        }
      } @else if (!lage.error()) {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </section>
  `,
  styles: `
    details.rettlinge summary {
      cursor: pointer;
      font-weight: 600;
    }
    .knopfzeile {
      flex-wrap: wrap;
      gap: 0.3rem;
    }
    .log-gross {
      position: fixed;
      inset: 0;
      z-index: 50;
      overflow: auto;
      padding: 1rem 1.5rem;
      background: var(--hintergrund, #fff);
      font-size: 1.5rem;
      line-height: 1.4;
    }
    .log-gross header {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 1rem;
      margin-bottom: 0.75rem;
    }
    .log-gross ul {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .log-gross li {
      padding: 0.35rem 0;
      border-bottom: 1px solid var(--rand, #ddd);
    }
    .log-gross li.nachricht {
      font-weight: 600;
    }
    .log-gross .zeit {
      display: inline-block;
      min-width: 4.5ch;
      margin-right: 0.5rem;
      opacity: 0.7;
    }
    .chip.aufzeichnung {
      background: var(--alarm);
      color: #fff;
    }
    h2 {
      display: flex;
      gap: 0.5rem;
      align-items: center;
    }
    .nachrichten,
    .liste-einfach {
      list-style: none;
      padding: 0;
      display: grid;
      gap: 0.4rem;
    }
    .nachrichten li {
      padding: 0.3rem 0.5rem;
      border-left: 3px solid var(--line);
    }
    .nachrichten li.an-mich {
      border-left-color: var(--alarm);
    }
    .nachrichten div {
      white-space: pre-wrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Einsatz {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;
  protected readonly telLink = telLink;

  /** Kennung des Einsatzes aus der Adresse. */
  readonly id = input.required<string>();
  /**
   * Teil der Ansicht: alles oder nur ein Seitenfenster der Lagekarte (EK-02, RE-03, NA-04).
   */
  readonly teil = input<EinsatzTeil>('alles');
  /** In der Lagekarte: Knöpfe mit Bezug zur Karte (RE-04). */
  readonly aufKarte = input(false);
  /** WZT-05: laufende Wasserzeiten je Konto (nur auf der Lagekarte). */
  readonly wasserzeiten = input<Map<string, WasserzeitChip> | null>(null);
  /** Link zur Navigations-App für einen Rettling mit Standort; leer = keiner. */
  readonly navigation = input<((r: RettlingDto) => string) | null>(null);
  /** Fundort eines Rettlings auf der Karte setzen. */
  readonly fundort = output<string>();
  /** Suchgebiet (PLS) für einen Rettling setzen. */
  readonly suchgebiet = output<string>();
  /** Rettling auf der Karte zeigen. */
  readonly zeigen = output<string>();

  protected readonly alles = computed(() => this.teil() === 'alles');
  protected zeigt(t: EinsatzTeil): boolean {
    return this.teil() === 'alles' || this.teil() === t;
  }

  /** Zugeklappte Gruppen der Rettlinge, je Gerät gemerkt (RE-03). */
  protected readonly zu = signal(new Set<string>(gemerkteListe(RETTLINGE_ZU)));
  protected readonly rettlingGruppen = computed(() =>
    rettlingeNachStand(this.lage.value()?.rettlinge ?? []),
  );
  protected zuklappen(stand: string, e: Event): void {
    const offen = (e.target as HTMLDetailsElement).open;
    const neu = new Set(this.zu());
    if (offen) neu.delete(stand);
    else neu.add(stand);
    if (neu.size === this.zu().size && [...neu].every((x) => this.zu().has(x))) return;
    this.zu.set(neu);
    try {
      localStorage.setItem(RETTLINGE_ZU, JSON.stringify([...neu]));
    } catch {
      // Speicher voll oder gesperrt: nur für diese Sitzung
    }
  }

  protected readonly nachfrage = signal<string | null>(null);
  protected readonly empfaenger = signal(new Set<string>());
  protected nachricht = '';
  protected rettlingName = '';
  protected rettlingBeschreibung = '';
  protected externeName = '';
  protected externeVorlage: string | null = null;
  protected nachAlle = false;
  protected readonly nachGruppen = new Set<string>();
  protected readonly nachPersonen = new Set<string>();
  protected readonly nachPartner: PartnerWahl = new Map();
  protected gemeinsamText = '';

  private readonly params = () => {
    const mandant = this.kontext.kennung();
    return mandant ? { mandant, id: this.id() } : undefined;
  };
  protected readonly lage = resource({
    params: this.params,
    loader: ({ params }) => this.api.invoke(lageAbfragen, params),
  });
  protected readonly log = resource({
    params: () => (this.lage.hasValue() ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(einsatzlogAbfragen, params),
  });
  /** Unwetterwarnungen, die den Einsatz betreffen (UW-04); der Server meldet dabei neue (UW-05). */
  protected readonly unwetter = resource({
    params: () => (this.hat('meteo') ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(einsatzUnwetterAbfragen, params),
  });
  /** Gross-Modus des Einsatzlogs für einen Bildschirm im Raum (LO-01): neuste Einträge zuerst. */
  protected readonly logGross = signal(false);
  protected readonly logNeusteZuerst = computed(() =>
    this.log.hasValue() ? [...(this.log.value() ?? [])].reverse() : [],
  );
  private readonly leitung = computed(
    () => !!this.lage.value()?.ich.leitung && !this.lage.value()?.einsatz.beendet,
  );
  protected readonly vorlagen = resource({
    params: () => (this.leitung() ? this.kontext.kennung() : undefined),
    loader: ({ params: mandant }) => this.api.invoke(vorlagenExterneAbfragen, { mandant }),
  });
  protected readonly aufgebot = resource({
    params: () => {
      const e = this.lage.value()?.einsatz;
      return this.leitung() && e
        ? { mandant: this.kontext.kennung(), id: e.einsatztypId }
        : undefined;
    },
    loader: ({ params }) => this.api.invoke(aufgebotOptionenAbfragen, params),
  });

  protected readonly aktiveOptionen = computed(() =>
    (this.lage.value()?.einrueckoptionen ?? []).filter((o) => o.aktiv),
  );
  protected readonly ungelesen = computed(() => {
    const l = this.lage.value();
    if (!l) {
      return 0;
    }
    const bis = l.ich.gelesenBis ? Date.parse(l.ich.gelesenBis) : 0;
    return l.nachrichten.filter((n) => Date.parse(n.zeit) > bis).length;
  });

  constructor() {
    neuLaden(
      () => {
        this.lage.reload();
        this.log.reload();
      },
      () => this.id(),
    );
    this.standortTeilen();
    const unwetterZeit = setInterval(() => {
      if (document.visibilityState === 'visible' && this.hat('meteo')) {
        this.unwetter.reload();
      }
    }, 120_000);
    inject(DestroyRef).onDestroy(() => clearInterval(unwetterZeit));
    // Gesehene Nachrichten als gelesen melden (NA-04).
    effect(() => {
      const l = this.lage.value();
      const letzte = l?.nachrichten.at(-1);
      if (l?.ich.teilnehmend && letzte && this.ungelesen() > 0) {
        void this.api
          .invoke(nachrichtenGelesen, { ...this.params()!, body: { bis: letzte.zeit } })
          .catch(() => undefined);
      }
    });
  }

  /**
   * Standort teilen, solange die Person mit einer Einrückoption teilnimmt, die das vorsieht (EK-01, EI-36).
   * Höchstens alle 20 s; die Lagekarte zeigt die Standorte (Etappe 5).
   */
  private standortTeilen(): void {
    let beobachtung: number | null = null;
    let zuletzt = 0;
    const stoppen = () => {
      if (beobachtung !== null) {
        navigator.geolocation.clearWatch(beobachtung);
        beobachtung = null;
      }
    };
    effect(() => {
      const l = this.lage.value();
      const option = l?.einrueckoptionen.find((o) => o.id === l.ich.einrueckoptionId);
      const teilen = !!l?.ich.teilnehmend && !l.einsatz.beendet && !!option?.standortTeilen;
      if (!teilen || !('geolocation' in navigator)) {
        stoppen();
        return;
      }
      if (beobachtung !== null) {
        return;
      }
      const mandant = this.kontext.kennung();
      beobachtung = navigator.geolocation.watchPosition(
        (p) => {
          if (Date.now() - zuletzt < 20_000) {
            return;
          }
          zuletzt = Date.now();
          void this.api
            .invoke(standortMelden, {
              mandant,
              body: {
                breite: p.coords.latitude,
                laenge: p.coords.longitude,
                genauigkeit: p.coords.accuracy,
                manuell: false,
              },
            })
            .catch(() => undefined);
        },
        () => undefined,
        { enableHighAccuracy: true, maximumAge: 10_000 },
      );
    });
    inject(DestroyRef).onDestroy(stoppen);
  }

  /** Statusmeldungen (ST-04 bis ST-08): eigener Eintrag, Gruppen, Anzeige. */
  protected readonly zielarten = ['keins', 'pls', 'posten', 'standort'];
  protected etaEingabe: number | null = null;
  protected readonly gruppierungWahl = signal<'keine' | 'rolle' | 'status'>('keine');
  protected get gruppierung(): 'keine' | 'rolle' | 'status' {
    return this.gruppierungWahl();
  }
  protected set gruppierung(w: 'keine' | 'rolle' | 'status') {
    this.gruppierungWahl.set(w);
  }
  protected readonly meinEintrag = computed(() => {
    const l = this.lage.value();
    return l?.einsatzkraefte.find((k) => k.kontoId === l.ich.kontoId) ?? null;
  });
  protected readonly verfuegbare = computed(() => {
    const l = this.lage.value();
    const ja = new Set((l?.status ?? []).filter((s) => s.verfuegbar).map((s) => s.code));
    return (l?.einsatzkraefte ?? []).filter((k) => k.status && ja.has(k.status)).length;
  });
  protected readonly gruppen = computed(() => {
    const l = this.lage.value();
    const alle = l?.einsatzkraefte ?? [];
    // EK-02: Im Seitenfenster «Einsatzkräfte» ist nach Spezialrolle gruppiert, solange nichts gewählt ist.
    const wahl = this.hat('status') ? this.gruppierungWahl() : 'keine';
    const w = wahl === 'keine' && this.teil() === 'kraefte' ? 'rolle' : wahl;
    if (w === 'keine') {
      return [{ titel: '', kraefte: alle }];
    }
    const schluessel = (k: EinsatzkraftDto) =>
      w === 'rolle' ? this.rollenName(k.spezialrolleId) || '–' : this.statusName(k.status);
    const reihenfolge =
      w === 'status'
        ? (l?.status ?? []).map((s) => s.name)
        : (l?.spezialrollen ?? []).map((r) => r.name);
    const map = new Map<string, EinsatzkraftDto[]>();
    for (const k of alle) {
      const g = schluessel(k);
      map.set(g, [...(map.get(g) ?? []), k]);
    }
    return [...map.entries()]
      .sort(([a], [b]) => {
        const ia = reihenfolge.indexOf(a);
        const ib = reihenfolge.indexOf(b);
        return (ia < 0 ? 999 : ia) - (ib < 0 ? 999 : ib) || a.localeCompare(b);
      })
      .map(([titel, kraefte]) => ({ titel, kraefte }));
  });

  protected statusName(code: string | null | undefined): string {
    return this.lage.value()?.status?.find((s) => s.code === code)?.name ?? code ?? '–';
  }

  protected statusFarbe(code: string | null | undefined): string {
    return farbe(this.lage.value()?.status?.find((s) => s.code === code)?.farbe ?? '#adb5bd');
  }

  protected zielName(z: { art: string; name?: string | null }): string {
    return (
      z.name ||
      this.transloco.translate(
        this.zielarten.includes(z.art) || z.art === 'markierung' || z.art === 'punkt'
          ? 'statuseinstellungen.zielart.' + z.art
          : z.art,
      )
    );
  }

  /** Minuten bis zum Eintreffen; «~» vor geschätzten Werten (ST-06). */
  protected etaMinuten(k: EinsatzkraftDto): string | null {
    if (!k.eta) {
      return null;
    }
    const min = Math.max(0, Math.round((Date.parse(k.eta) - Date.now()) / 60_000));
    return (k.etaQuelle === 'schaetzung' || k.etaQuelle === 'luftlinie' ? '~' : '') + min;
  }

  protected async statusWaehlen(kontoId: string | null, code: string): Promise<void> {
    await this.ausfuehren(null, () =>
      this.api.invoke(statusSetzen, {
        ...this.params()!,
        body: { kontoId, code, etaMinuten: null },
      }),
    );
  }

  protected async etaMelden(): Promise<void> {
    const min = this.etaEingabe;
    await this.ausfuehren(null, () =>
      this.api.invoke(statusSetzen, {
        ...this.params()!,
        body: { kontoId: null, code: null, etaMinuten: min },
      }),
    );
    this.etaEingabe = null;
  }

  protected async zielWaehlen(kontoId: string | null, art: string): Promise<void> {
    await this.ausfuehren(null, () =>
      this.api.invoke(zielSetzen, {
        ...this.params()!,
        body: { kontoId, art, id: null, breite: null, laenge: null, name: null },
      }),
    );
  }

  protected hat(funktion: string): boolean {
    return this.lage.value()?.funktionen.includes(funktion) ?? false;
  }

  protected optionName(id: string): string {
    return this.lage.value()?.einrueckoptionen.find((o) => o.id === id)?.name ?? '';
  }

  protected rollenName(id: string | null | undefined): string {
    return this.lage.value()?.spezialrollen.find((r) => r.id === id)?.name ?? '';
  }

  protected namenListe(konten: string[]): string {
    const namen = this.kontext.namen();
    return konten.map((k) => namen.get(k) ?? '?').join(', ');
  }

  protected werte(z: EinsatzlogDto): Record<string, string> {
    return logWerte(z, (k) => this.transloco.translate(k));
  }

  protected umschalten(menge: Set<string>, id: string): void {
    if (!menge.delete(id)) {
      menge.add(id);
    }
  }

  protected empfaengerUmschalten(id: string): void {
    const neu = new Set(this.empfaenger());
    if (!neu.delete(id)) {
      neu.add(id);
    }
    this.empfaenger.set(neu);
  }

  /** Zweiter Klick bestätigt (keine Browser-Dialoge). */
  private bestaetigt(schluessel: string): boolean {
    if (this.nachfrage() === schluessel) {
      this.nachfrage.set(null);
      return true;
    }
    this.nachfrage.set(schluessel);
    return false;
  }

  private async ausfuehren(
    erfolg: string | null,
    aufgabe: () => Promise<unknown>,
  ): Promise<boolean> {
    const ok = await this.aktion.ausfuehren(erfolg, aufgabe);
    this.lage.reload();
    this.log.reload();
    return ok;
  }

  protected annehmen(einrueckoptionId: string, wechseln: boolean): Promise<boolean> {
    return this.ausfuehren(null, () =>
      this.api.invoke(einsatzAnnehmen, { ...this.params()!, body: { einrueckoptionId, wechseln } }),
    );
  }

  protected async austreten(): Promise<void> {
    if (this.bestaetigt('austreten')) {
      await this.ausfuehren(null, () => this.api.invoke(einsatzAustreten, this.params()!));
    }
  }

  protected async beenden(): Promise<void> {
    if (this.bestaetigt('beenden')) {
      await this.ausfuehren('einsatz.beendet_meldung', () =>
        this.api.invoke(einsatzBeenden, this.params()!),
      );
    }
  }

  protected async rolle(konto: string, spezialrolleId: string | null): Promise<void> {
    await this.ausfuehren(null, () =>
      this.api.invoke(spezialrolleSetzen, { ...this.params()!, konto, body: { spezialrolleId } }),
    );
  }

  protected async entfernen(konto: string): Promise<void> {
    if (this.bestaetigt(konto)) {
      await this.ausfuehren(null, () =>
        this.api.invoke(einsatzkraftEntfernen, { ...this.params()!, konto }),
      );
    }
  }

  /** Aufzeichnung steuern (AR-02). */
  protected async aufzeichnen(aktion: 'start' | 'pause' | 'fortsetzen' | 'stopp'): Promise<void> {
    await this.ausfuehren(null, () =>
      this.api.invoke(aufzeichnungSteuern, { ...this.params()!, body: { aktion } }),
    );
  }

  protected async beitritt(erlaubt: boolean): Promise<void> {
    await this.ausfuehren(null, () =>
      this.api.invoke(beitrittErlauben, { ...this.params()!, body: { erlaubt } }),
    );
  }

  protected async nachbieten(): Promise<void> {
    const ok = await this.ausfuehren('einsatz.nachgeboten', () =>
      this.api.invoke(nachbieten, {
        ...this.params()!,
        body: {
          alle: this.nachAlle,
          gruppen: [...this.nachGruppen],
          personen: [...this.nachPersonen],
          partner: partnerAuswahl(this.nachPartner),
        },
      }),
    );
    if (ok) {
      this.nachAlle = false;
      this.nachGruppen.clear();
      this.nachPersonen.clear();
      this.nachPartner.clear();
    }
  }

  /** Nachricht in den gemeinsamen Kanal der Partnerorganisationen (PO-09). */
  protected async gemeinsamSenden(): Promise<void> {
    const ok = await this.ausfuehren(null, () =>
      this.api.invoke(gemeinsamSchreiben, {
        ...this.params()!,
        body: { text: this.gemeinsamText.trim() },
      }),
    );
    if (ok) {
      this.gemeinsamText = '';
    }
  }

  protected async senden(): Promise<void> {
    const ok = await this.ausfuehren(null, () =>
      this.api.invoke(nachrichtSenden, {
        ...this.params()!,
        body: {
          text: this.nachricht.trim(),
          empfaenger: [...this.empfaenger()],
          breite: null,
          laenge: null,
        },
      }),
    );
    if (ok) {
      this.nachricht = '';
      this.empfaenger.set(new Set());
    }
  }

  protected async rettling(): Promise<void> {
    const ok = await this.ausfuehren(null, () =>
      this.api.invoke(rettlingErfassen, {
        ...this.params()!,
        body: { name: leer(this.rettlingName), beschreibung: leer(this.rettlingBeschreibung) },
      }),
    );
    if (ok) {
      this.rettlingName = '';
      this.rettlingBeschreibung = '';
    }
  }

  protected async gerettet(rid: string, gerettet: boolean): Promise<void> {
    await this.ausfuehren(null, () =>
      this.api.invoke(gerettetSetzen, { ...this.params()!, rid, body: { gerettet } }),
    );
  }

  protected async fundortWeg(rid: string): Promise<void> {
    await this.ausfuehren(null, () =>
      this.api.invoke(fundortSetzen, {
        ...this.params()!,
        rid,
        body: { breite: null, laenge: null },
      }),
    );
  }

  protected async rettlingWeg(rid: string): Promise<void> {
    if (this.bestaetigt(rid)) {
      await this.ausfuehren(null, () =>
        this.api.invoke(rettlingEntfernen, { ...this.params()!, rid }),
      );
    }
  }

  protected async externe(): Promise<void> {
    const ok = await this.ausfuehren(null, () =>
      this.api.invoke(externeErfassen, {
        ...this.params()!,
        body: {
          vorlageId: this.externeVorlage,
          name: leer(this.externeName),
          beschreibung: null,
          kuerzel: null,
          farbe: null,
          spezialrolleId: null,
          breite: null,
          laenge: null,
        },
      }),
    );
    if (ok) {
      this.externeName = '';
      this.externeVorlage = null;
    }
  }

  protected async externeWeg(xid: string): Promise<void> {
    if (this.bestaetigt(xid)) {
      await this.ausfuehren(null, () =>
        this.api.invoke(externeEntfernen, { ...this.params()!, xid }),
      );
    }
  }
}
