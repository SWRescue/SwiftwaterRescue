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
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { adsbQuellenAbfragen } from '../../core/api/generiert/fn/mittel-verwaltung/adsb-quellen-abfragen';
import { helikoptereinstellungenAbfragen } from '../../core/api/generiert/fn/mittel-verwaltung/helikoptereinstellungen-abfragen';
import { helikoptereinstellungenAendern } from '../../core/api/generiert/fn/mittel-verwaltung/helikoptereinstellungen-aendern';
import { sicherheitseinstellungenAbfragen } from '../../core/api/generiert/fn/sicherheit-verwaltung/sicherheitseinstellungen-abfragen';
import { sicherheitseinstellungenAendern } from '../../core/api/generiert/fn/sicherheit-verwaltung/sicherheitseinstellungen-aendern';
import { umwelteinstellungenAbfragen } from '../../core/api/generiert/fn/sicherheit-verwaltung/umwelteinstellungen-abfragen';
import { umwelteinstellungenAendern } from '../../core/api/generiert/fn/sicherheit-verwaltung/umwelteinstellungen-aendern';
import { umweltquellenAbfragen } from '../../core/api/generiert/fn/sicherheit-verwaltung/umweltquellen-abfragen';
import { HelikoptereinstellungenDto } from '../../core/api/generiert/models/helikoptereinstellungen-dto';
import { SicherheitseinstellungenDto } from '../../core/api/generiert/models/sicherheitseinstellungen-dto';
import { UmwelteinstellungenDto } from '../../core/api/generiert/models/umwelteinstellungen-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { ALARMSTUFEN, Konfiguration } from '../einsatzkonfiguration/konfiguration';
import { umschalten } from '../lage-verwaltung/lage-einstellungen';
import { FliessVerwaltung } from '../umwelt/fliess-verwaltung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

const KAELTESCHUTZE = ['none', 'wet', 'dry'];

/** Zahlenliste aus einem Text («5; 10; 15»); null bei ungültigen Werten. */
export function zahlen(text: string): number[] | null {
  const w = text
    .split(/[;\s]+/)
    .filter(Boolean)
    .map((x) => Number(x.replace(',', '.')));
  return w.some((x) => !isFinite(x)) ? null : w;
}

interface SicherheitEntwurf {
  daten: SicherheitseinstellungenDto;
  baender: string;
  minuten: Record<string, string>;
}

interface HeliEntwurf extends HelikoptereinstellungenDto {
  liste: string;
}

/**
 * Verwaltung «Sicherheit und Umwelt»: Notruf (SO-06), Wasserzeit (WZT-02), Totmann (TM-01), Pegel und Abfluss (PA-05,
 * PA-08) mit dem Recht «Funktionen einstellen» und Helikopter (HE-02, HE-03, HE-05) mit dem Recht «Karte einstellen».
 */
@Component({
  selector: 'sw-sicherheit-einstellungen',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
    FliessVerwaltung,
  ],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <h2>{{ t('sicherheitseinstellungen.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (funktionenRecht() && sicherheit(); as e) {
        <sw-karte [titel]="t('sicherheitseinstellungen.notruf')">
          <form swAenderungen (ngSubmit)="sicherheitSpeichern(e)" data-test="sicherheit-form">
            <label class="feld">
              {{ t('sicherheitseinstellungen.empfaenger') }}
              <select name="empf" [(ngModel)]="e.daten.notruf.empfaenger">
                @for (x of ['nahe', 'leitung', 'alle']; track x) {
                  <option [value]="x">{{ t('sicherheitseinstellungen.empf.' + x) }}</option>
                }
              </select>
            </label>
            @if (e.daten.notruf.empfaenger === 'nahe') {
              <label class="feld">
                {{ t('sicherheitseinstellungen.umkreis_km') }}
                <input
                  name="numk"
                  type="number"
                  min="0.1"
                  max="50"
                  step="0.1"
                  [(ngModel)]="e.daten.notruf.umkreisKm"
                />
              </label>
            }
            <label class="feld">
              {{ t('sicherheitseinstellungen.halten') }}
              <input
                name="halten"
                type="number"
                min="0"
                max="10"
                [(ngModel)]="e.daten.notruf.haltenS"
              />
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.countdown') }}
              <input
                name="cd"
                type="number"
                min="0"
                max="30"
                [(ngModel)]="e.daten.notruf.countdownS"
              />
            </label>
            <label class="feld zeile">
              <input name="best" type="checkbox" [(ngModel)]="e.daten.notruf.bestaetigen" />
              {{ t('sicherheitseinstellungen.bestaetigen') }}
            </label>

            <h3>{{ t('sicherheit.wasserzeit') }}</h3>
            <label class="feld">
              {{ t('sicherheitseinstellungen.baender') }}
              <input name="baender" [(ngModel)]="e.baender" inputmode="decimal" />
              <small class="hinweis">{{ t('sicherheitseinstellungen.baender_hinweis') }}</small>
            </label>
            @for (k of kaelteschutze; track k) {
              <div class="feld">
                <label class="zeile">
                  <input
                    type="checkbox"
                    [name]="'ks' + k"
                    [ngModel]="!e.daten.wasserzeit.aus.includes(k)"
                    (ngModelChange)="
                      e.daten.wasserzeit.aus = umschalten(e.daten.wasserzeit.aus, k, !$event)
                    "
                  />
                  {{ t('sicherheit.schutz.' + k) }}
                </label>
                <input
                  [name]="'min' + k"
                  [(ngModel)]="e.minuten[k]"
                  inputmode="numeric"
                  [attr.aria-label]="
                    t('sicherheitseinstellungen.minuten', { schutz: t('sicherheit.schutz.' + k) })
                  "
                />
              </div>
            }
            <small class="hinweis">{{ t('sicherheitseinstellungen.minuten_hinweis') }}</small>
            <label class="feld">
              {{ t('sicherheitseinstellungen.standard') }}
              <select name="std" [(ngModel)]="e.daten.wasserzeit.standard">
                @for (k of kaelteschutze; track k) {
                  <option [value]="k">{{ t('sicherheit.schutz.' + k) }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.vorwarnung') }}
              <input
                name="vw"
                type="number"
                min="50"
                max="95"
                [(ngModel)]="e.daten.wasserzeit.vorwarnungProzent"
              />
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.stufe') }}
              <select name="wstufe" [(ngModel)]="e.daten.wasserzeit.stufe">
                @for (s of stufen; track s) {
                  <option [value]="s">{{ t('alarmstufe.' + s) }}</option>
                }
              </select>
            </label>
            <label class="feld zeile">
              <input name="auto" type="checkbox" [(ngModel)]="e.daten.wasserzeit.automatisch" />
              {{ t('sicherheitseinstellungen.automatisch') }}
            </label>
            @if (e.daten.wasserzeit.automatisch) {
              <label class="feld">
                {{ t('sicherheitseinstellungen.automatisch_s') }}
                <input
                  name="autos"
                  type="number"
                  min="10"
                  max="600"
                  [(ngModel)]="e.daten.wasserzeit.automatischS"
                />
              </label>
              <label class="feld">
                {{ t('sicherheitseinstellungen.stopp_s') }}
                <input
                  name="stopp"
                  type="number"
                  min="30"
                  max="1800"
                  [(ngModel)]="e.daten.wasserzeit.stoppS"
                />
              </label>
              <label class="feld">
                {{ t('sicherheitseinstellungen.abstand_m') }}
                <input
                  name="abst"
                  type="number"
                  min="5"
                  max="80"
                  [(ngModel)]="e.daten.wasserzeit.abstandM"
                />
              </label>
            }
            <label class="feld">
              {{ t('sicherheitseinstellungen.temperatur_umkreis') }}
              <input
                name="tumk"
                type="number"
                min="1"
                max="100"
                [(ngModel)]="e.daten.wasserzeit.umkreisKm"
              />
            </label>

            <h3>{{ t('sicherheit.totmann') }}</h3>
            <p class="hinweis">{{ t('sicherheitseinstellungen.totmann_hinweis') }}</p>
            <fieldset>
              <legend>{{ t('spezialrolle.titel') }}</legend>
              @for (r of rollen(); track r.id) {
                <label class="zeile">
                  <input
                    type="checkbox"
                    [name]="'r' + r.id"
                    [ngModel]="e.daten.totmann.rollen.includes(r.id)"
                    (ngModelChange)="
                      e.daten.totmann.rollen = umschalten(e.daten.totmann.rollen, r.id, $event)
                    "
                  />
                  <span translate="no">{{ r.name }}</span>
                </label>
              }
            </fieldset>
            <fieldset>
              <legend>{{ t('einrueckoption.titel') }}</legend>
              @for (o of optionen(); track o.id) {
                <label class="zeile">
                  <input
                    type="checkbox"
                    [name]="'o' + o.id"
                    [ngModel]="e.daten.totmann.optionen.includes(o.id)"
                    (ngModelChange)="
                      e.daten.totmann.optionen = umschalten(e.daten.totmann.optionen, o.id, $event)
                    "
                  />
                  <span translate="no">{{ o.name }}</span>
                </label>
              }
            </fieldset>
            <label class="feld zeile">
              <input name="twasser" type="checkbox" [(ngModel)]="e.daten.totmann.wasser" />
              {{ t('sicherheitseinstellungen.totmann_wasser') }}
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.still_min') }}
              <input
                name="smin"
                type="number"
                min="1"
                max="60"
                [(ngModel)]="e.daten.totmann.stillMin"
              />
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.still_m') }}
              <input
                name="sm"
                type="number"
                min="5"
                max="200"
                [(ngModel)]="e.daten.totmann.stillM"
              />
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.antwort_s') }}
              <input
                name="ants"
                type="number"
                min="15"
                max="600"
                [(ngModel)]="e.daten.totmann.antwortS"
              />
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.notruf_s') }}
              <input
                name="nots"
                type="number"
                min="0"
                max="1800"
                [(ngModel)]="e.daten.totmann.notrufS"
              />
            </label>
            <label class="feld zeile">
              <input name="verl" type="checkbox" [(ngModel)]="e.daten.totmann.verloren" />
              {{ t('sicherheitseinstellungen.verloren') }}
            </label>
            @if (e.daten.totmann.verloren) {
              <label class="feld">
                {{ t('sicherheitseinstellungen.verloren_min') }}
                <input
                  name="vmin"
                  type="number"
                  min="1"
                  max="60"
                  [(ngModel)]="e.daten.totmann.verlorenMin"
                />
              </label>
              <label class="feld">
                {{ t('sicherheitseinstellungen.stufe') }}
                <select name="vstufe" [(ngModel)]="e.daten.totmann.verlorenStufe">
                  @for (s of stufen; track s) {
                    <option [value]="s">{{ t('alarmstufe.' + s) }}</option>
                  }
                </select>
              </label>
            }
            <label class="feld zeile">
              <input name="bew" type="checkbox" [(ngModel)]="e.daten.totmann.bewegung" />
              {{ t('sicherheitseinstellungen.bewegung') }}
            </label>
            <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
              {{ t('allgemein.speichern') }}
            </button>
          </form>
        </sw-karte>
      }
      @if (funktionenRecht() && umwelt(); as u) {
        <sw-karte [titel]="t('umwelt.pegel')">
          <form swAenderungen (ngSubmit)="umweltSpeichern(u)" data-test="umwelt-form">
            <label class="feld">
              {{ t('sicherheitseinstellungen.umkreis_km') }}
              <input name="uumk" type="number" min="1" max="100" [(ngModel)]="u.umkreisKm" />
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.anzahl') }}
              <input name="anz" type="number" min="1" max="10" [(ngModel)]="u.anzahl" />
            </label>
            <label class="feld zeile">
              <input name="seen" type="checkbox" [(ngModel)]="u.seen" />
              {{ t('sicherheitseinstellungen.seen') }}
            </label>
            <h3>{{ t('umwelt.verwaltung.warnung') }}</h3>
            <p>
              <small>{{ t('umwelt.verwaltung.warnung_text') }}</small>
            </p>
            <label class="feld zeile">
              <input
                name="uwan"
                type="checkbox"
                data-test="pegelwarnung-an"
                [(ngModel)]="u.warnungAn"
              />
              {{ t('umwelt.verwaltung.warnung_an') }}
            </label>
            @if (u.warnungAn) {
              <label class="feld">
                {{ t('umwelt.verwaltung.anstieg_prozent') }}
                <input name="uwpz" type="number" min="5" max="200" [(ngModel)]="u.anstiegProzent" />
              </label>
              <label class="feld">
                {{ t('umwelt.verwaltung.anstieg_cm') }}
                <input name="uwcm" type="number" min="2" max="200" [(ngModel)]="u.anstiegCm" />
              </label>
              <label class="feld">
                {{ t('umwelt.verwaltung.zeitfenster') }}
                <input
                  name="uwzf"
                  type="number"
                  min="10"
                  max="120"
                  [(ngModel)]="u.zeitfensterMin"
                />
              </label>
              <label class="feld">
                {{ t('umwelt.verwaltung.flussaufwaerts') }}
                <input
                  name="uwfa"
                  type="number"
                  min="0"
                  max="100"
                  [(ngModel)]="u.flussaufwaertsKm"
                />
              </label>
              <label class="feld zeile">
                <input name="uwgs" type="checkbox" [(ngModel)]="u.gefahrenstufeWarnen" />
                {{ t('umwelt.verwaltung.gefahrenstufe') }}
              </label>
            }
            <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
              {{ t('allgemein.speichern') }}
            </button>
          </form>
          <h3>{{ t('sicherheitseinstellungen.quellen') }}</h3>
          <ul class="liste" data-test="umweltquellen">
            @for (q of umweltquellen.value() ?? []; track q.quelle) {
              <li>
                <b>{{ t('sicherheitseinstellungen.quelle.' + q.quelle) }}</b>
                {{ q.eingeschaltet ? '' : t('sicherheitseinstellungen.ausgeschaltet') }}
                @if (q.erfolgreich) {
                  ·
                  {{
                    t('sicherheitseinstellungen.erfolgreich', {
                      zeit: (q.erfolgreich | date: 'short'),
                    })
                  }}
                  · {{ q.stationen }} / {{ q.werte }}
                }
                @if (q.fehler) {
                  · <span translate="no">{{ q.fehler }}</span>
                }
              </li>
            }
          </ul>
        </sw-karte>
      }
      @if (funktionenRecht()) {
        <sw-fliess-verwaltung />
      }
      @if (karteRecht() && heli(); as h) {
        <sw-karte [titel]="t('heli.titel')">
          <form swAenderungen (ngSubmit)="heliSpeichern(h)" data-test="heli-form">
            <label class="feld zeile">
              <input name="han" type="checkbox" [(ngModel)]="h.an" />
              {{ t('heli.hauptschalter') }}
            </label>
            <fieldset>
              <legend>{{ t('sicherheitseinstellungen.quellen') }}</legend>
              @for (q of h.bekannteQuellen; track q) {
                <label class="zeile">
                  <input
                    type="checkbox"
                    [name]="'q' + q"
                    [ngModel]="h.quellen.includes(q)"
                    (ngModelChange)="h.quellen = umschalten(h.quellen, q, $event)"
                  />
                  {{ t('heli.quelle.' + q) }}
                </label>
              }
            </fieldset>
            <label class="feld">
              {{ t('heli.filter') }}
              <select name="hfilter" [(ngModel)]="h.filter">
                @for (f of ['rettung', 'heli', 'alle']; track f) {
                  <option [value]="f">{{ t('heli.filter_' + f) }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('heli.sichtbarkeit') }}
              <select name="hsicht" [(ngModel)]="h.sichtbarkeit">
                @for (s of ['alle', 'teilnehmende', 'leitung', 'niemand']; track s) {
                  <option [value]="s">{{ t('heli.sicht_' + s) }}</option>
                }
              </select>
            </label>
            <label class="feld zeile">
              <input name="hoeff" type="checkbox" [(ngModel)]="h.oeffentlich" />
              {{ t('heli.oeffentlich') }}
            </label>
            <label class="feld zeile">
              <input name="hrep" type="checkbox" [(ngModel)]="h.replay" />
              {{ t('heli.replay') }}
            </label>
            <label class="feld">
              {{ t('sicherheitseinstellungen.umkreis_km') }}
              <input name="humk" type="number" min="1" max="500" [(ngModel)]="h.umkreisKm" />
            </label>
            <label class="feld">
              {{ t('heli.max_hoehe') }}
              <input name="hhoehe" type="number" min="150" max="18000" [(ngModel)]="h.maxHoeheM" />
            </label>
            <label class="feld">
              {{ t('heli.max_alter') }}
              <input name="halter" type="number" min="10" max="600" [(ngModel)]="h.maxAlterS" />
            </label>
            <label class="feld">
              {{ t('heli.spur') }}
              <input name="hspur" type="number" min="0" max="60" [(ngModel)]="h.spurMin" />
            </label>
            <label class="feld">
              {{ t('heli.intervall') }}
              <input name="hint" type="number" min="2" max="120" [(ngModel)]="h.intervallS" />
            </label>
            <label class="feld">
              {{ t('heli.heim') }}
              <input name="hheim" type="number" min="0" max="500" [(ngModel)]="h.heimKm" />
              <small class="hinweis">{{ t('heli.heim_hinweis') }}</small>
            </label>
            <label class="feld">
              {{ t('heli.liste') }}
              <textarea name="hliste" rows="4" [(ngModel)]="h.liste"></textarea>
              <small class="hinweis">{{ t('heli.liste_hinweis') }}</small>
            </label>
            @if (typen().length) {
              <fieldset>
                <legend>{{ t('heli.je_typ') }}</legend>
                @for (typ of typen(); track typ.id) {
                  <label class="zeile">
                    <input
                      type="checkbox"
                      [name]="'ht' + typ.id"
                      [ngModel]="!h.einsatztypenAus.includes(typ.id)"
                      (ngModelChange)="
                        h.einsatztypenAus = umschalten(h.einsatztypenAus, typ.id, !$event)
                      "
                    />
                    <span translate="no">{{ typ.name }}</span>
                  </label>
                }
              </fieldset>
            }
            <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
              {{ t('allgemein.speichern') }}
            </button>
          </form>
          <h3>{{ t('sicherheitseinstellungen.quellen') }}</h3>
          <ul class="liste" data-test="adsbquellen">
            @for (q of adsbquellen.value() ?? []; track q.quelle) {
              <li>
                <b>{{ t('heli.quelle.' + q.quelle) }}</b>
                @if (q.erfolgreich) {
                  ·
                  {{
                    t('sicherheitseinstellungen.erfolgreich', {
                      zeit: (q.erfolgreich | date: 'short'),
                    })
                  }}
                } @else {
                  · {{ t('sicherheitseinstellungen.nie') }}
                }
                @if (q.fehler) {
                  · <span translate="no">{{ q.fehler }}</span>
                }
              </li>
            }
          </ul>
        </sw-karte>
      }
      @if (fehler(); as f) {
        <sw-meldung>{{ t(f) }}</sw-meldung>
      }
    </section>
  `,
  styles: `
    .liste {
      padding-left: 1.1rem;
    }
    textarea {
      font: inherit;
      font-size: 16px;
    }
    h3 {
      margin: 1rem 0 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SicherheitEinstellungen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly umschalten = umschalten;
  protected readonly kaelteschutze = KAELTESCHUTZE;
  protected readonly stufen = ALARMSTUFEN;
  protected readonly funktionenRecht = this.kontext.darf('cfg_func');
  protected readonly karteRecht = this.kontext.darf('cfg_map');

  private readonly mandantFunktionen = () =>
    this.funktionenRecht() ? this.kontext.kennung() || undefined : undefined;
  private readonly mandantKarte = () =>
    this.karteRecht() ? this.kontext.kennung() || undefined : undefined;

  private readonly sicherheitDaten = resource({
    params: this.mandantFunktionen,
    loader: ({ params: mandant }) => this.api.invoke(sicherheitseinstellungenAbfragen, { mandant }),
  });
  private readonly umweltDaten = resource({
    params: this.mandantFunktionen,
    loader: ({ params: mandant }) => this.api.invoke(umwelteinstellungenAbfragen, { mandant }),
  });
  protected readonly umweltquellen = resource({
    params: this.mandantFunktionen,
    loader: ({ params: mandant }) => this.api.invoke(umweltquellenAbfragen, { mandant }),
  });
  private readonly heliDaten = resource({
    params: this.mandantKarte,
    loader: ({ params: mandant }) => this.api.invoke(helikoptereinstellungenAbfragen, { mandant }),
  });
  protected readonly adsbquellen = resource({
    params: this.mandantKarte,
    loader: ({ params: mandant }) => this.api.invoke(adsbQuellenAbfragen, { mandant }),
  });

  protected readonly sicherheit = signal<SicherheitEntwurf | null>(null);
  protected readonly umwelt = signal<UmwelteinstellungenDto | null>(null);
  protected readonly heli = signal<HeliEntwurf | null>(null);

  protected readonly rollen = computed(() => this.konfiguration.daten.value()?.spezialrollen ?? []);
  protected readonly optionen = computed(
    () => this.konfiguration.daten.value()?.einrueckoptionen ?? [],
  );
  protected readonly typen = computed(() =>
    (this.konfiguration.daten.value()?.einsatztypen ?? []).filter((t) => t.aktiv),
  );
  protected readonly fehler = computed(() => {
    const e = this.sicherheitDaten.error() ?? this.umweltDaten.error() ?? this.heliDaten.error();
    return e ? fehlerSchluessel(e) : null;
  });

  constructor() {
    effect(() => {
      const d = this.sicherheitDaten.value();
      if (d) {
        const kopie = structuredClone(d);
        this.sicherheit.set({
          daten: kopie,
          baender: kopie.wasserzeit.baender.join('; '),
          minuten: Object.fromEntries(
            KAELTESCHUTZE.map((k) => [k, (kopie.wasserzeit.minuten[k] ?? []).join('; ')]),
          ),
        });
      }
    });
    effect(() => {
      const d = this.umweltDaten.value();
      if (d) {
        this.umwelt.set({ ...d });
      }
    });
    effect(() => {
      const d = this.heliDaten.value();
      if (d) {
        this.heli.set({
          ...structuredClone(d),
          liste: d.rettungsliste.map((r) => `${r.kennung} ${r.name}`).join('\n'),
        });
      }
    });
  }

  protected async sicherheitSpeichern(e: SicherheitEntwurf): Promise<void> {
    const baender = zahlen(e.baender);
    const minuten: Record<string, number[]> = {};
    for (const k of KAELTESCHUTZE) {
      const m = zahlen(e.minuten[k] ?? '');
      if (!m) {
        this.aktion.meldung.set({ text: 'fehler.sicherheit.minuten', fehler: true });
        return;
      }
      minuten[k] = m;
    }
    if (!baender) {
      this.aktion.meldung.set({ text: 'fehler.sicherheit.baender', fehler: true });
      return;
    }
    const d = e.daten;
    const n = (v: unknown) => Number(v);
    const body: SicherheitseinstellungenDto = {
      notruf: {
        ...d.notruf,
        umkreisKm: n(d.notruf.umkreisKm),
        haltenS: n(d.notruf.haltenS),
        countdownS: n(d.notruf.countdownS),
      },
      wasserzeit: {
        ...d.wasserzeit,
        baender,
        minuten,
        vorwarnungProzent: n(d.wasserzeit.vorwarnungProzent),
        automatischS: n(d.wasserzeit.automatischS),
        stoppS: n(d.wasserzeit.stoppS),
        abstandM: n(d.wasserzeit.abstandM),
        umkreisKm: n(d.wasserzeit.umkreisKm),
      },
      totmann: {
        ...d.totmann,
        stillMin: n(d.totmann.stillMin),
        stillM: n(d.totmann.stillM),
        antwortS: n(d.totmann.antwortS),
        notrufS: n(d.totmann.notrufS),
        verlorenMin: n(d.totmann.verlorenMin),
      },
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(sicherheitseinstellungenAendern, { mandant: this.kontext.kennung(), body }),
      )
    ) {
      this.sicherheitDaten.reload();
    }
  }

  protected async umweltSpeichern(u: UmwelteinstellungenDto): Promise<void> {
    const body: UmwelteinstellungenDto = {
      umkreisKm: Number(u.umkreisKm),
      anzahl: Number(u.anzahl),
      seen: u.seen,
      warnungAn: u.warnungAn ?? true,
      anstiegProzent: Number(u.anstiegProzent ?? 20),
      anstiegCm: Number(u.anstiegCm ?? 10),
      zeitfensterMin: Number(u.zeitfensterMin ?? 30),
      flussaufwaertsKm: Number(u.flussaufwaertsKm ?? 30),
      gefahrenstufeWarnen: u.gefahrenstufeWarnen ?? true,
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(umwelteinstellungenAendern, { mandant: this.kontext.kennung(), body }),
      )
    ) {
      this.umweltDaten.reload();
    }
  }

  protected async heliSpeichern(h: HeliEntwurf): Promise<void> {
    const rettungsliste = h.liste
      .split('\n')
      .map((z) => z.trim())
      .filter(Boolean)
      .map((z) => {
        const [kennung, ...name] = z.split(/\s+/);
        return { kennung: kennung.toUpperCase(), name: name.join(' ') };
      });
    const rest: Partial<HeliEntwurf> = { ...h };
    delete rest.liste;
    const body: HelikoptereinstellungenDto = {
      ...(rest as HelikoptereinstellungenDto),
      rettungsliste,
      umkreisKm: Number(h.umkreisKm),
      maxHoeheM: Number(h.maxHoeheM),
      maxAlterS: Number(h.maxAlterS),
      spurMin: Number(h.spurMin),
      intervallS: Number(h.intervallS),
      heimKm: Number(h.heimKm),
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(helikoptereinstellungenAendern, { mandant: this.kontext.kennung(), body }),
      )
    ) {
      this.heliDaten.reload();
      this.adsbquellen.reload();
    }
  }
}
