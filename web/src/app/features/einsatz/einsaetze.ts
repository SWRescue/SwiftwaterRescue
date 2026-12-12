import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { aufgebotOptionenAbfragen } from '../../core/api/generiert/fn/einsatz/aufgebot-optionen-abfragen';
import { einsaetzeAbfragen } from '../../core/api/generiert/fn/einsatz/einsaetze-abfragen';
import { einsatzStarten } from '../../core/api/generiert/fn/einsatz/einsatz-starten';
import { testalarmAbbrechen } from '../../core/api/generiert/fn/einsatz/testalarm-abbrechen';
import { testalarmSenden } from '../../core/api/generiert/fn/einsatz/testalarm-senden';
import { meineEinsatztypenAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/meine-einsatztypen-abfragen';
import { AufgebotOptionenDto } from '../../core/api/generiert/models/aufgebot-optionen-dto';
import { AufgebotPersonDto } from '../../core/api/generiert/models/aufgebot-person-dto';
import { WebPush } from '../../core/echtzeit/web-push';
import { Pwa } from '../../core/pwa/pwa';
import { DemoModus } from '../../core/demo/demo-modus';
import { neuLaden } from '../../core/echtzeit/neu-laden';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';
import { PartnerAufgebot, PartnerWahl, partnerAuswahl } from './partner-aufgebot';
import { unwetterAbfragen } from '../../core/api/generiert/fn/sicherheit/unwetter-abfragen';
import { Unwetterwarnung } from '../umwelt/unwetter';

interface Start {
  einsatztypId: string;
  meldung: string;
  alle: boolean;
  gruppen: Set<string>;
  personen: Set<string>;
  bezugId: string | null;
  alarmzeit: string;
  aufzeichnen: boolean;
  partner: PartnerWahl;
}

/** Wartezeit des persönlichen Testalarms (EI-42). */
export const TESTALARM_SEKUNDEN = 30;

export const STUFEN = ['Kritisch', 'Hoch', 'Normal', 'Leise'] as const;

/** Einsätze der Organisation (EI-01, EI-11), Einsatz starten mit Aufgebot (EI-02, EI-04) und Testalarm (EI-42). */
import { Uebungsplan } from '../planungen/uebungsplan';
import { Hinweise } from './hinweise';
import { angezeigterEinsatz, gemerkterEinsatz } from './einsatzwahl';
@Component({
  selector: 'sw-einsaetze',
  imports: [
    TranslocoDirective,
    FormsModule,
    DatePipe,
    RouterLink,
    Karte,
    Meldung,
    Uebungsplan,
    Hinweise,
    PartnerAufgebot,
    Unwetterwarnung,
  ],
  template: `
    <section *transloco="let t">
      <div class="knoepfe">
        <h2>{{ t('einsatz.titel') }}</h2>
        <a routerLink="../karte" class="knopf" data-test="karte-link">🗺 {{ t('karte.oeffnen') }}</a>
        @if (angezeigt(); as a) {
          <a [routerLink]="[a.id]" class="knopf haupt" data-test="einsatz-laufend">{{
            t('einsatz.laufenden_oeffnen')
          }}</a>
        }
        @if (startbar().length > 0) {
          <button type="button" class="haupt" (click)="neu()" data-test="einsatz-neu">
            {{ t('einsatz.starten') }}
          </button>
        }
      </div>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (!demo.aktiv()) {
        @if (!angezeigt()) {
          <sw-hinweise />
        }
        <sw-uebungsplan />
      }
      @if (unwetter.value(); as u) {
        @if (u.warnungen.length || !u.erreichbar) {
          <sw-karte [titel]="t('unwetter.aktuell')" data-test="unwetter-liste">
            @if (!u.erreichbar) {
              <sw-meldung>{{ t('unwetter.nicht_erreichbar') }}</sw-meldung>
            }
            @for (w of u.warnungen; track w.id) {
              <sw-unwetterwarnung [warnung]="w" />
            }
          </sw-karte>
        }
      }
      @if (einsaetze.error()) {
        <sw-meldung>{{ t(fehler(einsaetze.error())) }}</sw-meldung>
      }
      @if (start(); as s) {
        <sw-karte [titel]="t('einsatz.starten')">
          <form (ngSubmit)="starten(s)" data-test="einsatz-form">
            <label class="feld">
              {{ t('einsatz.typ') }}
              <select name="typ" [ngModel]="s.einsatztypId" (ngModelChange)="typWaehlen($event)">
                @for (typ of startbar(); track typ.id) {
                  <option [ngValue]="typ.id" translate="no">{{ typ.name }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('einsatz.meldung') }}
              <textarea name="meldung" [(ngModel)]="s.meldung" required maxlength="500"></textarea>
            </label>
            @if (optionen.value(); as o) {
              @if (o.bezug !== 'Kein') {
                <label class="feld">
                  {{ t('einsatz.bezug') }}
                  <select name="bezug" [(ngModel)]="s.bezugId" [required]="o.bezug === 'Pflicht'">
                    <option [ngValue]="null">{{ t('einsatz.ohne_bezug') }}</option>
                    @for (b of o.bezuege; track b.id) {
                      <option [ngValue]="b.id" translate="no">
                        {{ b.typname }} – {{ b.meldung }} ({{
                          b.alarmzeit | date: 'dd.MM.yyyy HH:mm'
                        }})
                      </option>
                    }
                  </select>
                </label>
              }
              <fieldset data-test="aufgebot">
                <legend>{{ t('einsatz.aufgebot') }}</legend>
                @if (o.alleErlaubt) {
                  <label class="zeile">
                    <input name="alle" type="checkbox" [(ngModel)]="s.alle" />
                    {{ t('einsatz.alle') }}
                  </label>
                }
                @if (!s.alle) {
                  @for (g of o.gruppen; track g.id) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="s.gruppen.has(g.id)"
                        (change)="umschalten(s.gruppen, g.id)"
                      />
                      <span class="punkt" [style.background]="farbe(g.farbe)"></span>
                      <span translate="no">{{ g.name }}</span>
                      <small class="hinweis">{{
                        t('einsatz.einsatzfaehig', { n: g.einsatzfaehig, von: g.mitglieder })
                      }}</small>
                    </label>
                  }
                  @if (o.personen.length > 0) {
                    <details>
                      <summary>{{ t('einsatz.einzelpersonen') }}</summary>
                      <input
                        name="filter"
                        type="search"
                        [(ngModel)]="personenFilter"
                        [placeholder]="t('allgemein.suchen')"
                      />
                      @for (p of gefiltert(o.personen, personenFilter); track p.kontoId) {
                        <label class="zeile">
                          <input
                            type="checkbox"
                            [checked]="s.personen.has(p.kontoId)"
                            (change)="umschalten(s.personen, p.kontoId)"
                          />
                          <span translate="no">{{ p.name }}</span>
                          @if (!p.einsatzfaehig) {
                            <small class="hinweis">{{ t('einsatz.abwesend') }}</small>
                          }
                        </label>
                      }
                    </details>
                  }
                }
              </fieldset>
              <sw-partner-aufgebot [typId]="s.einsatztypId" [wahl]="s.partner" />
            } @else if (optionen.error()) {
              <sw-meldung>{{ t(fehler(optionen.error())) }}</sw-meldung>
            }
            <label class="zeile">
              <input name="aufzeichnen" type="checkbox" [(ngModel)]="s.aufzeichnen" />
              {{ t('aufzeichnung.beim_start') }}
            </label>
            <label class="feld">
              {{ t('einsatz.alarmzeit') }}
              <input name="alarmzeit" type="datetime-local" [(ngModel)]="s.alarmzeit" />
              <small class="hinweis">{{ t('einsatz.alarmzeit_hinweis') }}</small>
            </label>
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('einsatz.alarmieren') }}
              </button>
              <button type="button" (click)="start.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
      <div class="tabelle">
        <table class="liste" data-test="einsaetze">
          <tbody>
            @for (e of einsaetze.value() ?? []; track e.id) {
              <tr [class.gedimmt]="e.beendet">
                <td>
                  <span class="punkt" [style.background]="farbe(e.typfarbe)"></span>
                  <a [routerLink]="[e.id]" translate="no">{{ e.typname }}</a>
                  @if (!e.beendet && e.id === angezeigt()?.id && mehrere()) {
                    <span class="chip">{{ t('einsatz.gemerkt') }}</span>
                  }
                  @if (e.beendet) {
                    <span class="chip">{{ t('einsatz.beendet') }}</span>
                  } @else if (e.teilnehmend) {
                    <span class="chip">{{ t('einsatz.teilnehmend') }}</span>
                  } @else if (e.aufgeboten) {
                    <span class="chip alarm">{{ t('einsatz.nicht_angenommen') }}</span>
                  }
                </td>
                <td translate="no">{{ e.meldung }}</td>
                <td>{{ e.alarmzeit | date: 'dd.MM.yyyy HH:mm' }}</td>
                <td>{{ t('einsatz.anzahl', { n: e.teilnehmende }) }}</td>
              </tr>
            } @empty {
              <tr>
                <td class="hinweis">{{ t('einsatz.keine') }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      @if (!demo.aktiv()) {
        <sw-karte [titel]="t('push.titel')">
          @if (!pwa.nativ) {
            <p class="hinweis">{{ t('push.stand.' + push.stand()) }}</p>
          }
          <div class="knoepfe">
            @if (pwa.installierbar()) {
              <button type="button" (click)="pwa.installieren()" data-test="installieren">
                {{ t('pwa.installieren') }}
              </button>
            }
            @if (push.stand() === 'aus') {
              <button type="button" (click)="pushSchalten(true)" data-test="push-an">
                {{ t('push.einschalten') }}
              </button>
            } @else if (push.stand() === 'an') {
              <button type="button" (click)="pushSchalten(false)">
                {{ t('push.ausschalten') }}
              </button>
            }
            <select [(ngModel)]="teststufe" [attr.aria-label]="t('push.stufe')">
              @for (s of stufen; track s) {
                <option [value]="s">{{ t('alarmstufe.' + s) }}</option>
              }
            </select>
            @if (countdown(); as c) {
              <span data-test="testalarm-countdown">{{ t('push.testalarm_in', { s: c }) }}</span>
              <button type="button" (click)="testalarmAbbrechen()" data-test="testalarm-abbrechen">
                {{ t('allgemein.abbrechen') }}
              </button>
            } @else {
              <button
                type="button"
                [disabled]="aktion.laeuft()"
                (click)="testalarm()"
                data-test="testalarm"
              >
                {{ t('push.testalarm') }}
              </button>
            }
          </div>
        </sw-karte>
      }
    </section>
  `,
  styles: `
    .gedimmt {
      opacity: 0.6;
    }
    .chip.alarm {
      background: var(--alarm);
      color: #fff;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Einsaetze {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly push = inject(WebPush);
  protected readonly pwa = inject(Pwa);
  protected readonly demo = inject(DemoModus);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;
  protected readonly stufen = STUFEN;
  protected teststufe = 'Normal';
  protected personenFilter = '';

  protected readonly start = signal<Start | null>(null);
  protected readonly einsaetze = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(einsaetzeAbfragen, { mandant }),
  });
  /** Aktuelle Unwetterwarnungen ohne Einsatz (UW-06); ohne Freigabe liefert der Server 403 und die Liste bleibt weg. */
  protected readonly unwetter = resource({
    params: () => (this.demo.aktiv() ? undefined : this.kontext.kennung() || undefined),
    loader: ({ params: mandant }) => this.api.invoke(unwetterAbfragen, { mandant }),
  });
  private readonly typen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineEinsatztypenAbfragen, { mandant }),
  });
  protected readonly startbar = computed(() =>
    (this.typen.value() ?? []).filter((t) => t.darfStarten),
  );
  private readonly typId = signal<string | null>(null);
  protected readonly optionen = resource({
    params: () => {
      const id = this.typId();
      return id ? { mandant: this.kontext.kennung(), id } : undefined;
    },
    loader: async ({ params }) => {
      const o = await this.api.invoke(aufgebotOptionenAbfragen, params);
      this.vorauswahl(o);
      return o;
    },
  });

  /** EI-35: gemerkte Wahl des Geräts, sonst Teilnahme, sonst der neuste laufende Einsatz. */
  protected readonly gemerkt = computed(() => gemerkterEinsatz(this.kontext.kennung()));
  protected readonly angezeigt = computed(() =>
    angezeigterEinsatz(this.einsaetze.value() ?? [], this.gemerkt()),
  );
  protected readonly mehrere = computed(
    () => (this.einsaetze.value() ?? []).filter((e) => !e.beendet).length > 1,
  );

  constructor() {
    neuLaden(() => this.einsaetze.reload());
    if (!this.demo.aktiv()) {
      void this.push.pruefen();
    }
  }

  protected neu(): void {
    const typ = this.startbar()[0];
    this.start.set({
      einsatztypId: typ.id,
      meldung: '',
      alle: false,
      gruppen: new Set(),
      personen: new Set(),
      bezugId: null,
      alarmzeit: '',
      aufzeichnen: typ.aufzeichnung,
      partner: new Map(),
    });
    this.typId.set(typ.id);
  }

  protected typWaehlen(id: string): void {
    const s = this.start();
    if (s) {
      this.start.set({
        ...s,
        einsatztypId: id,
        aufzeichnen: this.startbar().find((t) => t.id === id)?.aufzeichnung ?? false,
        gruppen: new Set(),
        personen: new Set(),
        bezugId: null,
        partner: new Map(),
      });
      this.typId.set(id);
    }
  }

  private vorauswahl(o: AufgebotOptionenDto): void {
    const s = this.start();
    if (s && s.gruppen.size === 0) {
      for (const g of o.gruppen.filter((g) => g.vorausgewaehlt)) {
        s.gruppen.add(g.id);
      }
    }
  }

  /** Filterbare Liste der Einzelpersonen (EI-23); gewählte bleiben sichtbar. */
  protected gefiltert(personen: AufgebotPersonDto[], filter: string): AufgebotPersonDto[] {
    const f = filter.trim().toLowerCase();
    const gewaehlt = this.start()?.personen;
    return f
      ? personen.filter((p) => p.name.toLowerCase().includes(f) || gewaehlt?.has(p.kontoId))
      : personen;
  }

  protected umschalten(menge: Set<string>, id: string): void {
    if (!menge.delete(id)) {
      menge.add(id);
    }
  }

  protected async starten(s: Start): Promise<void> {
    const mandant = this.kontext.kennung();
    let id = '';
    const ok = await this.aktion.ausfuehren(null, async () => {
      const kurz = this.api.invoke(einsatzStarten, {
        mandant,
        body: {
          einsatztypId: s.einsatztypId,
          meldung: s.meldung.trim(),
          alle: s.alle,
          gruppen: s.alle ? null : [...s.gruppen],
          personen: s.alle ? null : [...s.personen],
          bezugId: s.bezugId,
          alarmzeit: s.alarmzeit ? new Date(s.alarmzeit).toISOString() : null,
          aufzeichnen: s.aufzeichnen,
          partner: partnerAuswahl(s.partner),
        },
      });
      id = (await kurz).id;
    });
    if (ok) {
      this.start.set(null);
      await this.router.navigate([id], { relativeTo: this.route });
    }
  }

  /** EI-42: Der Server löst den Testalarm nach 30 s aus; so lange läuft die Anzeige und er lässt sich abbrechen. */
  protected readonly countdown = signal(0);
  private countdownTimer: ReturnType<typeof setInterval> | undefined;
  private readonly aufraeumen = inject(DestroyRef).onDestroy(() =>
    clearInterval(this.countdownTimer),
  );

  protected async testalarm(): Promise<void> {
    const ok = await this.aktion.ausfuehren('push.test_geplant', () =>
      this.api.invoke(testalarmSenden, {
        mandant: this.kontext.kennung(),
        body: { stufe: this.teststufe, verzoegerungSekunden: TESTALARM_SEKUNDEN },
      }),
    );
    if (ok) {
      this.countdown.set(TESTALARM_SEKUNDEN);
      clearInterval(this.countdownTimer);
      this.countdownTimer = setInterval(() => {
        this.countdown.update((c) => Math.max(0, c - 1));
        if (!this.countdown()) {
          clearInterval(this.countdownTimer);
        }
      }, 1000);
    }
  }

  protected async testalarmAbbrechen(): Promise<void> {
    clearInterval(this.countdownTimer);
    this.countdown.set(0);
    await this.aktion.ausfuehren('push.test_abgebrochen', () =>
      this.api.invoke(testalarmAbbrechen, { mandant: this.kontext.kennung() }),
    );
  }

  protected async pushSchalten(an: boolean): Promise<void> {
    await this.aktion.ausfuehren(null, () =>
      an ? this.push.einschalten() : this.push.ausschalten(),
    );
  }
}
