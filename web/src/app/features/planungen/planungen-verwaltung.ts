import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { planungAendern } from '../../core/api/generiert/fn/planungen/planung-aendern';
import { planungAnlegen } from '../../core/api/generiert/fn/planungen/planung-anlegen';
import { planungKopieren } from '../../core/api/generiert/fn/planungen/planung-kopieren';
import { planungLoeschen } from '../../core/api/generiert/fn/planungen/planung-loeschen';
import { planungZuruecksetzen } from '../../core/api/generiert/fn/planungen/planung-zuruecksetzen';
import { planungenAbfragen } from '../../core/api/generiert/fn/planungen/planungen-abfragen';
import { planungsauswahlAbfragen } from '../../core/api/generiert/fn/planungen/planungsauswahl-abfragen';
import { planungPartnerAbfragen } from '../../core/api/generiert/fn/planungen/planung-partner-abfragen';
import { PlanungAnfrage } from '../../core/api/generiert/models/planung-anfrage';
import { PlanungPartnerDto } from '../../core/api/generiert/models/planung-partner-dto';
import { PlanungDto } from '../../core/api/generiert/models/planung-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { umschalten } from '../checklisten/checklisten-verwaltung';
import { iso, lokal } from '../organisation/verfuegbarkeit-formulare';
import { OeffentlichSchalter } from '../oeffentlich/oeffentlich-schalter';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { UebungselementeVerwaltung } from './uebungselemente-verwaltung';

/** Planung im Formular; Zeiten als Wert von datetime-local, ohne Id = neu. */
export interface PlanungsEntwurf {
  id: string | null;
  titel: string;
  meldung: string;
  einsatztypId: string;
  uebungsleitung: string[];
  gruppen: string[];
  personen: string[];
  alle: boolean;
  imPlan: boolean;
  beginn: string;
  ende: string;
  ort: string;
  angaben: string;
  anmeldungAn: boolean;
  anmeldungFuerAlle: boolean;
  anmeldungGruppen: string[];
  anmeldeschluss: string;
  angemeldeteAufbieten: boolean;
  /** Gemeinsame Übung: Gruppen und Übungsleitung der Partner (PO-10). */
  partner: PlanungPartnerDto[];
}

/** Gruppe bzw. Person der Übungsleitung eines Partners umschalten; leere Einträge fallen weg (PO-10). */
export function partnerUmschalten(
  liste: PlanungPartnerDto[],
  partnerId: string,
  art: 'gruppen' | 'leitung',
  id: string,
): PlanungPartnerDto[] {
  const alt = liste.find((p) => p.partnerId === partnerId) ?? {
    partnerId,
    gruppen: [],
    leitung: [],
  };
  const neu = { ...alt, [art]: umschalten(alt[art], id) };
  return [...liste.filter((p) => p.partnerId !== partnerId), neu].filter(
    (p) => p.gruppen.length > 0 || p.leitung.length > 0,
  );
}

/** Ist die Gruppe bzw. Person beim Partner gewählt? */
export function partnerGewaehlt(
  liste: PlanungPartnerDto[],
  partnerId: string,
  art: 'gruppen' | 'leitung',
  id: string,
): boolean {
  return liste.find((p) => p.partnerId === partnerId)?.[art].includes(id) ?? false;
}

/** Leerer Entwurf mit dem ersten wählbaren Einsatztyp. */
export function neuerEntwurf(typId: string): PlanungsEntwurf {
  return {
    id: null,
    titel: '',
    meldung: '',
    einsatztypId: typId,
    uebungsleitung: [],
    gruppen: [],
    personen: [],
    alle: false,
    imPlan: false,
    beginn: '',
    ende: '',
    ort: '',
    angaben: '',
    anmeldungAn: false,
    anmeldungFuerAlle: true,
    anmeldungGruppen: [],
    anmeldeschluss: '',
    angemeldeteAufbieten: false,
    partner: [],
  };
}

/** Entwurf aus einer bestehenden Planung. */
export function entwurfAus(p: PlanungDto): PlanungsEntwurf {
  const d = p.daten;
  return {
    id: p.id,
    titel: d.titel ?? '',
    meldung: d.meldung ?? '',
    einsatztypId: d.einsatztypId,
    uebungsleitung: [...(d.uebungsleitung ?? [])],
    gruppen: [...(d.gruppen ?? [])],
    personen: [...(d.personen ?? [])],
    alle: d.alle,
    imPlan: d.imPlan,
    beginn: lokal(d.beginn),
    ende: lokal(d.ende),
    ort: d.ort ?? '',
    angaben: d.angaben ?? '',
    anmeldungAn: d.anmeldungAn,
    anmeldungFuerAlle: d.anmeldungFuerAlle,
    anmeldungGruppen: [...(d.anmeldungGruppen ?? [])],
    anmeldeschluss: lokal(d.anmeldeschluss),
    angemeldeteAufbieten: d.angemeldeteAufbieten,
    partner: (d.partner ?? []).map((x) => ({
      ...x,
      gruppen: [...x.gruppen],
      leitung: [...x.leitung],
    })),
  };
}

/** Anfrage an den Server; ohne Anmeldung fallen deren Angaben weg. */
export function planungAnfrage(f: PlanungsEntwurf): PlanungAnfrage {
  const an = f.imPlan && f.anmeldungAn;
  return {
    titel: f.titel.trim(),
    meldung: f.meldung.trim(),
    einsatztypId: f.einsatztypId,
    uebungsleitung: f.uebungsleitung,
    gruppen: f.alle ? [] : f.gruppen,
    personen: f.personen.filter((p) => !f.uebungsleitung.includes(p)),
    alle: f.alle,
    imPlan: f.imPlan,
    beginn: iso(f.beginn),
    ende: iso(f.ende),
    ort: leer(f.ort),
    angaben: leer(f.angaben),
    anmeldungAn: an,
    anmeldungFuerAlle: f.anmeldungFuerAlle,
    anmeldungGruppen: an && !f.anmeldungFuerAlle ? f.anmeldungGruppen : [],
    anmeldeschluss: an ? iso(f.anmeldeschluss) : null,
    angemeldeteAufbieten: an && f.angemeldeteAufbieten,
    partner: f.partner,
  };
}

/**
 * Verwaltung «Übungen» mit dem Recht «Übungen vorbereiten» (UE-01, UE-06 bis UE-09): Planungen mit Titel,
 * Aufgebotsmeldung, Übungsleitung und Aufgebot, Übungsplan und Anmeldung; kopieren und nach dem Ende zurücksetzen.
 */
@Component({
  selector: 'sw-planungen-verwaltung',
  imports: [
    AenderungenMelden,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
    UebungselementeVerwaltung,
    OeffentlichSchalter,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('planungen.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (liste.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }

      <sw-karte [titel]="t('planungen.liste')">
        <table class="tabelle" data-test="planungen">
          <tbody>
            @for (p of liste.value() ?? []; track p.id) {
              <tr>
                <td>
                  <b translate="no">{{ p.daten.titel }}</b>
                  @if (p.laeuft) {
                    <span class="chip">{{ t('planungen.laeuft') }}</span>
                  } @else if (p.einsatzId) {
                    <span class="chip">{{ t('planungen.durchgefuehrt') }}</span>
                  }
                  <br />
                  <small>
                    <span translate="no">{{ p.typname }}</span>
                    @if (p.daten.beginn) {
                      · {{ p.daten.beginn | date: 'short' }}
                    }
                    @if (p.daten.imPlan) {
                      · {{ t('planungen.im_plan') }}
                    }
                    @if (p.daten.anmeldungAn) {
                      ·
                      {{
                        t('planungen.antworten', {
                          ja: zaehlen(p, true),
                          nein: zaehlen(p, false),
                        })
                      }}
                    }
                  </small>
                  @if (p.anmeldungen.length) {
                    <details>
                      <summary>{{ t('planungen.anmeldungen') }}</summary>
                      <ul>
                        @for (a of p.anmeldungen; track a.kontoId) {
                          <li>
                            {{ a.teilnahme ? '✓' : '✕' }}
                            <span translate="no">{{ a.name }}</span>
                            @if (a.bemerkung) {
                              – <i translate="no">{{ a.bemerkung }}</i>
                            }
                          </li>
                        }
                      </ul>
                    </details>
                  }
                  @if (elementeVon() === p.id) {
                    <sw-uebungselemente-verwaltung [planungId]="p.id" [auswahl]="auswahl.value()" />
                  }
                  @if (oeffentlichVon() === p.id) {
                    <sw-oeffentlich-schalter [mandant]="kontext.kennung()" [planungId]="p.id" />
                  }
                </td>
                <td class="knoepfe">
                  @if (!p.einsatzId) {
                    <button type="button" (click)="bearbeiten(p)">
                      {{ t('allgemein.bearbeiten') }}
                    </button>
                  } @else if (!p.laeuft) {
                    <button type="button" data-test="zuruecksetzen" (click)="zuruecksetzen(p)">
                      {{ t('planungen.zuruecksetzen') }}
                    </button>
                  }
                  <button
                    type="button"
                    data-test="elemente-zeigen"
                    (click)="elementeVon.set(elementeVon() === p.id ? null : p.id)"
                  >
                    {{ t('uebung.elemente') }}
                  </button>
                  @if (!p.einsatzId) {
                    <button
                      type="button"
                      data-test="oeffentlich-zeigen"
                      (click)="oeffentlichVon.set(oeffentlichVon() === p.id ? null : p.id)"
                    >
                      {{ t('oeffentlich.titel') }}
                    </button>
                  }
                  <button type="button" (click)="kopieren(p)">
                    {{ t('planungen.kopieren') }}
                  </button>
                  @if (!p.laeuft) {
                    <button type="button" class="gefahr" (click)="loeschen(p)">
                      {{
                        t(
                          nachfrage() === p.id
                            ? 'allgemein.wirklich_loeschen'
                            : 'allgemein.loeschen'
                        )
                      }}
                    </button>
                  }
                </td>
              </tr>
            } @empty {
              <tr>
                <td class="hinweis">{{ t('planungen.keine') }}</td>
              </tr>
            }
          </tbody>
        </table>
        @if (auswahl.value()?.typen?.length) {
          <button type="button" data-test="neue-planung" (click)="neu()">
            {{ t('planungen.neu') }}
          </button>
        } @else if (auswahl.hasValue()) {
          <p class="hinweis">{{ t('planungen.kein_typ') }}</p>
        }
      </sw-karte>

      @if (entwurf(); as f) {
        <sw-karte [titel]="t(f.id ? 'planungen.bearbeiten' : 'planungen.neu')">
          <form swAenderungen (ngSubmit)="speichern(f)" data-test="planungen-form">
            <label class="feld">
              {{ t('planungen.titel_feld') }}
              <input name="titel" required maxlength="100" [(ngModel)]="f.titel" />
            </label>
            <label class="feld">
              {{ t('planungen.meldung') }}
              <textarea name="meldung" required maxlength="500" [(ngModel)]="f.meldung"></textarea>
            </label>
            <label class="feld">
              {{ t('planungen.typ') }}
              <select
                name="typ"
                [(ngModel)]="f.einsatztypId"
                (ngModelChange)="partnerTyp.set($event)"
              >
                @for (typ of auswahl.value()?.typen ?? []; track typ.id) {
                  <option [value]="typ.id" translate="no">{{ typ.name }}</option>
                }
              </select>
            </label>

            <fieldset data-test="leitung">
              <legend>{{ t('planungen.uebungsleitung') }}</legend>
              <p class="hinweis">{{ t('planungen.uebungsleitung_hinweis') }}</p>
              <div class="wahl">
                @for (p of personen(); track p.id) {
                  <label>
                    <input
                      type="checkbox"
                      [checked]="f.uebungsleitung.includes(p.id)"
                      (change)="f.uebungsleitung = umschalten(f.uebungsleitung, p.id)"
                    />
                    <span translate="no">{{ p.name }}</span>
                  </label>
                }
              </div>
            </fieldset>

            <fieldset>
              <legend>{{ t('planungen.aufgebot') }}</legend>
              <label>
                <input type="checkbox" name="alle" [(ngModel)]="f.alle" />
                {{ t('planungen.alle') }}
              </label>
              @if (!f.alle) {
                <div class="wahl">
                  @for (g of gruppen(); track g.id) {
                    <label>
                      <input
                        type="checkbox"
                        [checked]="f.gruppen.includes(g.id)"
                        (change)="f.gruppen = umschalten(f.gruppen, g.id)"
                      />
                      <span translate="no">{{ g.name }}</span>
                    </label>
                  }
                </div>
              }
              <details>
                <summary>{{ t('planungen.personen', { anzahl: f.personen.length }) }}</summary>
                <div class="wahl">
                  @for (p of personen(); track p.id) {
                    @if (!f.uebungsleitung.includes(p.id)) {
                      <label>
                        <input
                          type="checkbox"
                          [checked]="f.personen.includes(p.id)"
                          (change)="f.personen = umschalten(f.personen, p.id)"
                        />
                        <span translate="no">{{ p.name }}</span>
                      </label>
                    }
                  }
                </div>
              </details>
            </fieldset>

            @if (partnerOptionen.value(); as po) {
              @if (po.length) {
                <fieldset data-test="planung-partner">
                  <legend>{{ t('planungen.partner') }}</legend>
                  <p class="hinweis">{{ t('planungen.partner_hinweis') }}</p>
                  @for (o of po; track o.partnerId) {
                    <div>
                      <b translate="no">{{ o.name }}</b>
                      @if (o.fehler; as fe) {
                        <small class="hinweis">{{ t('fehler.' + fe) }}</small>
                      } @else {
                        <div class="wahl">
                          @for (g of o.gruppen; track g.id) {
                            <label>
                              <input
                                type="checkbox"
                                [checked]="gewaehlt(f.partner, o.partnerId, 'gruppen', g.id)"
                                (change)="
                                  f.partner = partnerUmschalten(
                                    f.partner,
                                    o.partnerId,
                                    'gruppen',
                                    g.id
                                  )
                                "
                              />
                              <span translate="no">{{ g.name }}</span>
                            </label>
                          }
                        </div>
                        <details>
                          <summary>{{ t('planungen.partner_leitung') }}</summary>
                          <div class="wahl">
                            @for (p of o.personen ?? []; track p.id) {
                              <label>
                                <input
                                  type="checkbox"
                                  [checked]="gewaehlt(f.partner, o.partnerId, 'leitung', p.id)"
                                  (change)="
                                    f.partner = partnerUmschalten(
                                      f.partner,
                                      o.partnerId,
                                      'leitung',
                                      p.id
                                    )
                                  "
                                />
                                <span translate="no">{{ p.name }}</span>
                              </label>
                            }
                          </div>
                        </details>
                      }
                    </div>
                  }
                </fieldset>
              }
            }

            <fieldset>
              <legend>{{ t('planungen.uebungsplan') }}</legend>
              <label>
                <input type="checkbox" name="imPlan" [(ngModel)]="f.imPlan" />
                {{ t('planungen.im_plan_zeigen') }}
              </label>
              <label class="feld">
                {{ t('planungen.beginn') }}
                <input name="beginn" type="datetime-local" [(ngModel)]="f.beginn" />
              </label>
              <label class="feld">
                {{ t('planungen.ende') }}
                <input name="ende" type="datetime-local" [(ngModel)]="f.ende" />
              </label>
              <label class="feld">
                {{ t('planungen.ort') }}
                <input name="ort" maxlength="200" [(ngModel)]="f.ort" />
              </label>
              <label class="feld">
                {{ t('planungen.angaben') }}
                <textarea name="angaben" maxlength="2000" [(ngModel)]="f.angaben"></textarea>
              </label>
              @if (f.imPlan) {
                <label>
                  <input type="checkbox" name="anmeldungAn" [(ngModel)]="f.anmeldungAn" />
                  {{ t('planungen.anmeldung_an') }}
                </label>
                @if (f.anmeldungAn) {
                  <label>
                    <input
                      type="radio"
                      name="fuerAlle"
                      [value]="true"
                      [(ngModel)]="f.anmeldungFuerAlle"
                    />
                    {{ t('planungen.anmeldung_alle') }}
                  </label>
                  <label>
                    <input
                      type="radio"
                      name="fuerAlle"
                      [value]="false"
                      [(ngModel)]="f.anmeldungFuerAlle"
                    />
                    {{ t('planungen.anmeldung_gruppen') }}
                  </label>
                  @if (!f.anmeldungFuerAlle) {
                    <div class="wahl">
                      @for (g of gruppen(); track g.id) {
                        <label>
                          <input
                            type="checkbox"
                            [checked]="f.anmeldungGruppen.includes(g.id)"
                            (change)="f.anmeldungGruppen = umschalten(f.anmeldungGruppen, g.id)"
                          />
                          <span translate="no">{{ g.name }}</span>
                        </label>
                      }
                    </div>
                  }
                  <label class="feld">
                    {{ t('planungen.anmeldeschluss') }}
                    <input
                      name="anmeldeschluss"
                      type="datetime-local"
                      [(ngModel)]="f.anmeldeschluss"
                    />
                  </label>
                  <label>
                    <input type="checkbox" name="aufbieten" [(ngModel)]="f.angemeldeteAufbieten" />
                    {{ t('planungen.angemeldete_aufbieten') }}
                  </label>
                }
              }
            </fieldset>

            <div class="knoepfe">
              <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="entwurf.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
    </section>
  `,
  styles: `
    fieldset label {
      display: block;
    }
    .wahl {
      max-height: 14rem;
      overflow: auto;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PlanungenVerwaltung {
  private readonly api = inject(Api);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly oeffentlichVon = signal<string | null>(null);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly umschalten = umschalten;
  protected readonly entwurf = signal<PlanungsEntwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly elementeVon = signal<string | null>(null);

  protected readonly liste = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(planungenAbfragen, { mandant }),
  });

  protected readonly auswahl = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(planungsauswahlAbfragen, { mandant }),
  });

  /** Typ, für den die Auswahl bei den Partnern geladen ist (PO-10). */
  protected readonly partnerTyp = signal<string | null>(null);
  protected readonly partnerOptionen = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      const typ = this.partnerTyp();
      return mandant && typ ? { mandant, typ } : undefined;
    },
    loader: ({ params }) => this.api.invoke(planungPartnerAbfragen, params),
  });
  protected readonly partnerUmschalten = partnerUmschalten;
  protected readonly gewaehlt = partnerGewaehlt;

  protected readonly personen = computed(() => this.auswahl.value()?.personen ?? []);
  protected readonly gruppen = computed(() => this.auswahl.value()?.gruppen ?? []);

  protected zaehlen(p: PlanungDto, teilnahme: boolean): number {
    return p.anmeldungen.filter((a) => a.teilnahme === teilnahme).length;
  }

  protected neu(): void {
    const f = neuerEntwurf(this.auswahl.value()?.typen[0]?.id ?? '');
    this.entwurf.set(f);
    this.partnerTyp.set(f.einsatztypId || null);
  }

  protected bearbeiten(p: PlanungDto): void {
    this.entwurf.set(entwurfAus(p));
    this.partnerTyp.set(p.daten.einsatztypId);
  }

  protected async speichern(f: PlanungsEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = planungAnfrage(f);
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        f.id
          ? this.api.invoke(planungAendern, { mandant, id: f.id, body })
          : this.api.invoke(planungAnlegen, { mandant, body }),
      )
    ) {
      this.entwurf.set(null);
      this.liste.reload();
    }
  }

  protected async kopieren(p: PlanungDto): Promise<void> {
    if (
      await this.aktion.ausfuehren('planungen.kopiert', () =>
        this.api.invoke(planungKopieren, { mandant: this.kontext.kennung(), id: p.id }),
      )
    ) {
      this.liste.reload();
    }
  }

  protected async zuruecksetzen(p: PlanungDto): Promise<void> {
    if (
      await this.aktion.ausfuehren('planungen.zurueckgesetzt', () =>
        this.api.invoke(planungZuruecksetzen, { mandant: this.kontext.kennung(), id: p.id }),
      )
    ) {
      this.liste.reload();
    }
  }

  /** Zweiter Klick löscht. */
  protected async loeschen(p: PlanungDto): Promise<void> {
    if (this.nachfrage() !== p.id) {
      this.nachfrage.set(p.id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('planungen.geloescht', () =>
        this.api.invoke(planungLoeschen, { mandant: this.kontext.kennung(), id: p.id }),
      )
    ) {
      this.liste.reload();
    }
  }
}
