import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { festeStandorteAbfragen } from '../../core/api/generiert/fn/lage/feste-standorte-abfragen';
import { routingTesten } from '../../core/api/generiert/fn/einsatzkonfiguration/routing-testen';
import { statusvorgabenAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/statusvorgaben-abfragen';
import { statusvorgabenSpeichern } from '../../core/api/generiert/fn/einsatzkonfiguration/statusvorgaben-speichern';
import { RoutingErgebnisDto } from '../../core/api/generiert/models/routing-ergebnis-dto';
import { StatustypDto } from '../../core/api/generiert/models/statustyp-dto';
import { StatusvorgabenDto } from '../../core/api/generiert/models/statusvorgaben-dto';
import { StatuszielDto } from '../../core/api/generiert/models/statusziel-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Konfiguration } from './konfiguration';

/** Status, die die Automatik setzt; sie lassen sich je Typ nicht ausblenden. */
export const AUTOMATISCH = ['travel', 'base', 'site', 'nopos', 'lost'];
export const ZIELARTEN = ['keins', 'pls', 'posten', 'standort'];

const TYP_VORGABE: StatustypDto = {
  aus: [],
  radiusPls: 300,
  radiusPosten: 100,
  radiusStandort: 100,
  radiusMarkierung: 100,
  warnung: true,
};

/** Statusmeldungen und Eintreffzeit (ST-01 bis ST-10): Statusliste, Berechnung, Routingdienst, Radien je Typ, Ziele je Einrückoption. */
@Component({
  selector: 'sw-status-einstellungen',
  imports: [AenderungenMelden, Zahlbereich, TranslocoDirective, FormsModule, Karte, Meldung],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <h2>{{ t('statuseinstellungen.titel') }}</h2>
      <p class="hinweis">{{ t('statuseinstellungen.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (daten.error()) {
        <sw-meldung>{{ t(fehler(daten.error())) }}</sw-meldung>
      }
      @if (entwurf(); as e) {
        <form swAenderungen (ngSubmit)="speichern(e)" data-test="status-form">
          <sw-karte>
            <h3>{{ t('statuseinstellungen.liste') }}</h3>
            <div class="tabelle">
              <table class="liste" data-test="status-liste">
                <tbody>
                  @for (s of e.liste; track $index; let i = $index) {
                    <tr>
                      <td>
                        <input
                          type="color"
                          [name]="'farbe' + i"
                          [(ngModel)]="s.farbe"
                          [attr.aria-label]="t('statuseinstellungen.farbe')"
                        />
                      </td>
                      <td>
                        <input
                          [name]="'name' + i"
                          [(ngModel)]="s.name"
                          required
                          maxlength="40"
                          translate="no"
                          [attr.aria-label]="t('statuseinstellungen.name')"
                        />
                        @if (s.system) {
                          <span class="chip">{{ t('statuseinstellungen.system') }}</span>
                        }
                      </td>
                      <td>
                        <label class="zeile">
                          <input type="checkbox" [name]="'verf' + i" [(ngModel)]="s.verfuegbar" />
                          {{ t('statuseinstellungen.verfuegbar') }}
                        </label>
                      </td>
                      <td>
                        @if (!s.system) {
                          <label class="zeile">
                            <input type="checkbox" [name]="'aktiv' + i" [(ngModel)]="s.aktiv" />
                            {{ t('einsatztyp.aktiv') }}
                          </label>
                        }
                      </td>
                      <td>
                        <button
                          type="button"
                          [disabled]="i === 0"
                          (click)="schieben(e, i, -1)"
                          [attr.aria-label]="t('statuseinstellungen.hoch')"
                        >
                          ↑
                        </button>
                        @if (!s.system) {
                          <button type="button" class="gefahr" (click)="e.liste.splice(i, 1)">
                            {{ t('allgemein.loeschen') }}
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <button type="button" (click)="neuerStatus(e)" data-test="status-neu">
              {{ t('statuseinstellungen.neu') }}
            </button>
          </sw-karte>

          <sw-karte>
            <h3>{{ t('statuseinstellungen.berechnung') }}</h3>
            <label class="feld">
              {{ t('statuseinstellungen.umwegfaktor') }}
              <input
                name="umweg"
                type="number"
                step="0.1"
                min="1"
                max="3"
                [(ngModel)]="e.umwegfaktor"
              />
            </label>
            <label class="feld">
              {{ t('statuseinstellungen.rueckfall') }}
              <input
                name="rueckfall"
                type="number"
                step="1"
                min="5"
                max="150"
                [(ngModel)]="e.rueckfallKmh"
              />
            </label>
            <label class="feld">
              {{ t('statuseinstellungen.routing') }}
              <select name="routingArt" [(ngModel)]="e.routingArt">
                <option [ngValue]="null">{{ t('statuseinstellungen.routing_kein') }}</option>
                <option value="osrm">OSRM</option>
                <option value="valhalla">Valhalla</option>
              </select>
            </label>
            @if (e.routingArt) {
              <label class="feld">
                {{ t('statuseinstellungen.routing_url') }}
                <input
                  name="routingUrl"
                  type="url"
                  [(ngModel)]="e.routingUrl"
                  maxlength="300"
                  placeholder="https://router.example.org"
                />
              </label>
              <small class="hinweis">{{ t('statuseinstellungen.routing_hinweis') }}</small>
              <div class="knoepfe">
                <button
                  type="button"
                  [disabled]="aktion.laeuft() || !e.routingUrl"
                  (click)="testen(e)"
                  data-test="routing-test"
                >
                  {{ t('statuseinstellungen.testen') }}
                </button>
              </div>
              @if (test(); as r) {
                <sw-meldung [art]="r.ok ? 'erfolg' : 'fehler'" data-test="routing-ergebnis">
                  @if (r.ok) {
                    {{
                      t('statuseinstellungen.test_ok', {
                        ms: r.millisekunden,
                        min: minuten(r.sekunden),
                        km: km(r.meter),
                      })
                    }}
                  } @else {
                    {{ t('statuseinstellungen.test_fehler', { ms: r.millisekunden }) }}
                    <span translate="no">{{ r.http ?? '' }} {{ r.fehler ?? '' }}</span>
                  }
                </sw-meldung>
              }
            }
          </sw-karte>

          <sw-karte>
            <h3>{{ t('statuseinstellungen.typen') }}</h3>
            @for (typ of typen(); track typ.id) {
              @let tt = typVon(e, typ.id);
              <details>
                <summary translate="no">{{ typ.name }}</summary>
                <label class="feld">
                  {{ t('statuseinstellungen.radius_pls') }}
                  <input
                    [name]="'rp' + typ.id"
                    type="number"
                    min="20"
                    max="5000"
                    [(ngModel)]="tt.radiusPls"
                  />
                </label>
                <label class="feld">
                  {{ t('statuseinstellungen.radius_posten') }}
                  <input
                    [name]="'rpo' + typ.id"
                    type="number"
                    min="20"
                    max="5000"
                    [(ngModel)]="tt.radiusPosten"
                  />
                </label>
                <label class="feld">
                  {{ t('statuseinstellungen.radius_standort') }}
                  <input
                    [name]="'rs' + typ.id"
                    type="number"
                    min="20"
                    max="5000"
                    [(ngModel)]="tt.radiusStandort"
                  />
                </label>
                <label class="feld">
                  {{ t('statuseinstellungen.radius_markierung') }}
                  <input
                    [name]="'rm' + typ.id"
                    type="number"
                    min="20"
                    max="5000"
                    [(ngModel)]="tt.radiusMarkierung"
                  />
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [name]="'w' + typ.id" [(ngModel)]="tt.warnung" />
                  {{ t('statuseinstellungen.warnung') }}
                </label>
                <fieldset>
                  <legend>{{ t('statuseinstellungen.ausgeblendet') }}</legend>
                  @for (s of e.liste; track s.code) {
                    @if (s.code && !automatisch(s.code)) {
                      <label class="zeile">
                        <input
                          type="checkbox"
                          [checked]="tt.aus.includes(s.code)"
                          (change)="umschalten(tt, s.code)"
                        />
                        <span translate="no">{{ s.name }}</span>
                      </label>
                    }
                  }
                </fieldset>
              </details>
            }
          </sw-karte>

          <sw-karte>
            <h3>{{ t('statuseinstellungen.ziele') }}</h3>
            <p class="hinweis">{{ t('statuseinstellungen.ziele_hinweis') }}</p>
            @for (o of optionen(); track o.id) {
              @let z = zielVon(e, o.code, o.standortTeilen);
              <details>
                <summary translate="no">{{ o.name }}</summary>
                <label class="feld">
                  {{ t('statuseinstellungen.ziel') }}
                  <select [name]="'za' + o.code" [(ngModel)]="z.zielart">
                    @for (a of zielarten; track a) {
                      <option [value]="a">{{ t('statuseinstellungen.zielart.' + a) }}</option>
                    }
                  </select>
                </label>
                @if (z.zielart === 'standort') {
                  <label class="feld">
                    {{ t('statuseinstellungen.standort') }}
                    <select [name]="'zs' + o.code" [(ngModel)]="z.standortId">
                      <option [ngValue]="null">{{ t('statuseinstellungen.naechster') }}</option>
                      @for (s of standorte(); track s.id) {
                        <option [ngValue]="s.id" translate="no">{{ s.name }}</option>
                      }
                    </select>
                  </label>
                  <label class="feld">
                    {{ t('statuseinstellungen.folgeziel') }}
                    <select [name]="'fa' + o.code" [(ngModel)]="z.folgezielart">
                      @for (a of zielarten; track a) {
                        <option [value]="a">{{ t('statuseinstellungen.zielart.' + a) }}</option>
                      }
                    </select>
                  </label>
                  @if (z.folgezielart === 'standort') {
                    <label class="feld">
                      {{ t('statuseinstellungen.standort') }}
                      <select [name]="'fs' + o.code" [(ngModel)]="z.folgeStandortId">
                        <option [ngValue]="null">{{ t('statuseinstellungen.naechster') }}</option>
                        @for (s of standorte(); track s.id) {
                          <option [ngValue]="s.id" translate="no">{{ s.name }}</option>
                        }
                      </select>
                    </label>
                  }
                }
                <label class="feld">
                  {{ t('statuseinstellungen.anfangsstatus') }}
                  <select [name]="'as' + o.code" [(ngModel)]="z.anfangsstatus">
                    <option [ngValue]="null">{{ t('statuseinstellungen.abgeleitet') }}</option>
                    @for (s of e.liste; track s.code) {
                      @if (s.code) {
                        <option [ngValue]="s.code" translate="no">{{ s.name }}</option>
                      }
                    }
                  </select>
                </label>
              </details>
            }
          </sw-karte>

          <div class="knoepfe sbar">
            <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
              {{ t('allgemein.speichern') }}
            </button>
            <button type="button" (click)="zuruecksetzen()">
              {{ t('allgemein.abbrechen') }}
            </button>
          </div>
        </form>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusEinstellungen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly zielarten = ZIELARTEN;

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(statusvorgabenAbfragen, { mandant }),
  });
  private readonly feste = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(festeStandorteAbfragen, { mandant }),
  });

  protected readonly entwurf = signal<StatusvorgabenDto | null>(null);
  protected readonly test = signal<RoutingErgebnisDto | null>(null);
  protected readonly typen = computed(() =>
    (this.konfiguration.daten.value()?.einsatztypen ?? []).filter((x) => x.aktiv),
  );
  protected readonly optionen = computed(() =>
    (this.konfiguration.daten.value()?.einrueckoptionen ?? []).filter((x) => x.aktiv),
  );
  protected readonly standorte = computed(() =>
    (this.feste.value()?.standorte ?? []).filter((s) => s.aktiv),
  );

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.entwurf.set(kopie(d));
      }
    });
  }

  protected automatisch(code: string): boolean {
    return AUTOMATISCH.includes(code);
  }

  protected typVon(e: StatusvorgabenDto, id: string): StatustypDto {
    return (e.typen[id] ??= { ...TYP_VORGABE, aus: [] });
  }

  protected zielVon(e: StatusvorgabenDto, code: string, teilen: boolean): StatuszielDto {
    return (e.ziele[code] ??= {
      zielart: teilen ? 'pls' : 'keins',
      standortId: null,
      folgezielart: 'keins',
      folgeStandortId: null,
      anfangsstatus: null,
    });
  }

  protected umschalten(t: StatustypDto, code: string): void {
    t.aus = t.aus.includes(code) ? t.aus.filter((c) => c !== code) : [...t.aus, code];
  }

  protected schieben(e: StatusvorgabenDto, i: number, d: number): void {
    const [s] = e.liste.splice(i, 1);
    e.liste.splice(i + d, 0, s);
  }

  protected neuerStatus(e: StatusvorgabenDto): void {
    e.liste.push({
      code: '',
      name: '',
      farbe: '#7b2cbf',
      verfuegbar: false,
      aktiv: true,
      system: false,
    });
  }

  protected minuten(s: number | string | null): string {
    return s == null ? '–' : String(Math.round(Number(s) / 60));
  }

  protected km(m: number | string | null): string {
    return m == null ? '–' : (Number(m) / 1000).toFixed(1);
  }

  protected zuruecksetzen(): void {
    const d = this.daten.value();
    this.entwurf.set(d ? kopie(d) : null);
    this.test.set(null);
  }

  protected async testen(e: StatusvorgabenDto): Promise<void> {
    this.test.set(null);
    await this.aktion.ausfuehren(null, async () => {
      this.test.set(
        await this.api.invoke(routingTesten, {
          mandant: this.kontext.kennung(),
          body: { art: e.routingArt ?? '', url: e.routingUrl ?? '' },
        }),
      );
    });
  }

  protected async speichern(e: StatusvorgabenDto): Promise<void> {
    const body: StatusvorgabenDto = {
      ...e,
      umwegfaktor: Number(e.umwegfaktor),
      rueckfallKmh: Number(e.rueckfallKmh),
      routingArt: e.routingArt || null,
      routingUrl: e.routingArt ? (e.routingUrl ?? '').trim() || null : null,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(statusvorgabenSpeichern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
    }
  }
}

function kopie(d: StatusvorgabenDto): StatusvorgabenDto {
  return JSON.parse(JSON.stringify(d)) as StatusvorgabenDto;
}
