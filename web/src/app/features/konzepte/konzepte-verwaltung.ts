import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
  viewChild,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { konzeptAendern } from '../../core/api/generiert/fn/konzepte/konzept-aendern';
import { konzeptAktivSetzen } from '../../core/api/generiert/fn/konzepte/konzept-aktiv-setzen';
import { konzeptAnlegen } from '../../core/api/generiert/fn/konzepte/konzept-anlegen';
import { konzeptAusEinsatz } from '../../core/api/generiert/fn/konzepte/konzept-aus-einsatz';
import { konzeptKopieren } from '../../core/api/generiert/fn/konzepte/konzept-kopieren';
import { konzeptLoeschen } from '../../core/api/generiert/fn/konzepte/konzept-loeschen';
import { konzeptVerschieben } from '../../core/api/generiert/fn/konzepte/konzept-verschieben';
import { konzepteAbfragen } from '../../core/api/generiert/fn/konzepte/konzepte-abfragen';
import { konzeptquellenAbfragen } from '../../core/api/generiert/fn/konzepte/konzeptquellen-abfragen';
import { konzepttypSpeichern } from '../../core/api/generiert/fn/konzepte/konzepttyp-speichern';
import { lageeinstellungenAbfragen } from '../../core/api/generiert/fn/lage/lageeinstellungen-abfragen';
import { KonzeptDto } from '../../core/api/generiert/models/konzept-dto';
import { KonzeptquelleDto } from '../../core/api/generiert/models/konzeptquelle-dto';
import { KonzepttypDto } from '../../core/api/generiert/models/konzepttyp-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { umschalten } from '../checklisten/checklisten-verwaltung';
import { LL } from '../lage/geo';
import { Gewaessernetze } from '../lage/gewaessernetze';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { KonzeptVorschau } from './konzept-vorschau';
import {
  abschnitt,
  ARTEN,
  braucht,
  Elementart,
  entwurfAus,
  konzeptAnfrage,
  konzeptEntwurf,
  Konzeptentwurf,
  neuerEntwurf,
  neuesElement,
  punktLesen,
  rechteckUm,
  VERHALTEN,
} from './konzepte';

/** Wohin ein Klick auf die Vorschaukarte geht: Bereich, A, B oder die Punkte eines Elements. */
type Klickziel = 'bereich' | 'a' | 'b' | string;

/**
 * Verwaltung «Einsatzkonzepte» mit dem Recht «Einsatzkonzepte verwalten» (KZ-01 bis KZ-04, KZ-08, KZ-10):
 * Konzepte mit Geltungsbereich (Fläche oder Abschnitt am Gewässer), Elementen und Verhalten je Einsatztyp.
 */
@Component({
  selector: 'sw-konzepte-verwaltung',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
    KonzeptVorschau,
  ],
  providers: [Gewaessernetze],
  template: `
    <section *transloco="let t">
      <h2>{{ t('konzepte.titel') }}</h2>
      <p class="hinweis">{{ t('konzepte.einleitung') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }

      <sw-karte [titel]="t('konzepte.liste')">
        <table class="tabelle" data-test="konzepte">
          <tbody>
            @for (k of konzepte(); track k.id; let i = $index; let letzte = $last) {
              <tr [class.inaktiv]="!k.aktiv">
                <td>
                  <b translate="no">{{ k.daten.name }}</b>
                  @if (!k.aktiv) {
                    <span class="chip">{{ t('konzepte.inaktiv') }}</span>
                  }
                  <br />
                  <small>
                    {{ t('konzepte.geltung_' + k.daten.geltung) }}
                    · {{ t('konzepte.elemente_anzahl', { anzahl: k.daten.elemente?.length ?? 0 }) }}
                    @if (+k.geladen) {
                      · {{ t('konzepte.geladen_anzahl', { anzahl: k.geladen }) }}
                    }
                    @if (k.zuletztGeladen) {
                      · {{ t('konzepte.zuletzt', { zeit: (k.zuletztGeladen | date: 'short') }) }}
                    }
                  </small>
                </td>
                <td class="knoepfe">
                  <button type="button" (click)="bearbeiten(k)">
                    {{ t('allgemein.bearbeiten') }}
                  </button>
                  <button type="button" [disabled]="i === 0" (click)="verschieben(k, -1)">↑</button>
                  <button type="button" [disabled]="letzte" (click)="verschieben(k, 1)">↓</button>
                  <button type="button" data-test="aktiv" (click)="aktivSetzen(k, !k.aktiv)">
                    {{ t(k.aktiv ? 'konzepte.deaktivieren' : 'konzepte.aktivieren') }}
                  </button>
                  <button type="button" (click)="kopieren(k)">{{ t('konzepte.kopieren') }}</button>
                  @if (!+k.geladen || daten.value()?.endgueltigLoeschen) {
                    <button type="button" class="gefahr" (click)="loeschen(k)">
                      {{
                        t(
                          nachfrage() === k.id
                            ? 'allgemein.wirklich_loeschen'
                            : +k.geladen
                              ? 'konzepte.endgueltig_loeschen'
                              : 'allgemein.loeschen'
                        )
                      }}
                    </button>
                  }
                </td>
              </tr>
            } @empty {
              <tr>
                <td class="hinweis">{{ t('konzepte.keine') }}</td>
              </tr>
            }
          </tbody>
        </table>
        <div class="knoepfe">
          <button type="button" data-test="neues-konzept" (click)="neu()">
            {{ t('konzepte.neu') }}
          </button>
          <button type="button" data-test="aus-einsatz" (click)="quellenZeigen()">
            {{ t('konzepte.aus_einsatz') }}
          </button>
        </div>
        @if (quellen(); as q) {
          <div class="quellen" data-test="quellen">
            <p class="hinweis">{{ t('konzepte.aus_einsatz_hinweis') }}</p>
            @for (e of q; track e.id) {
              <button type="button" class="quelle" (click)="uebernehmen(e)">
                <span translate="no">{{ e.meldung }}</span>
                <small>
                  <span translate="no">{{ e.typname }}</span> · {{ e.alarmzeit | date: 'short' }}
                  @if (e.laeuft) {
                    · {{ t('konzepte.laeuft') }}
                  }
                </small>
              </button>
            } @empty {
              <p class="hinweis">{{ t('konzepte.keine_einsaetze') }}</p>
            }
          </div>
        }
      </sw-karte>

      <sw-karte [titel]="t('konzepte.typen')">
        <p class="hinweis">{{ t('konzepte.typen_hinweis') }}</p>
        <table class="tabelle" data-test="konzepttypen">
          <tbody>
            @for (ty of daten.value()?.typen ?? []; track ty.einsatztypId) {
              <tr>
                <td>
                  <span translate="no">{{ ty.name }}</span>
                  @if (!ty.funktion) {
                    <br /><small class="hinweis">{{ t('konzepte.funktion_aus') }}</small>
                  }
                </td>
                <td>
                  <select
                    [attr.aria-label]="t('konzepte.verhalten')"
                    [ngModel]="ty.verhalten"
                    (ngModelChange)="typSpeichern(ty, $event, ty.anschluss)"
                  >
                    @for (v of verhaltenListe; track v) {
                      <option [value]="v">{{ t('konzepte.verhalten_' + v) }}</option>
                    }
                  </select>
                </td>
                <td>
                  <label>
                    <input
                      type="checkbox"
                      [checked]="ty.anschluss"
                      (change)="typSpeichern(ty, ty.verhalten, !ty.anschluss)"
                    />
                    {{ t('konzepte.anschluss') }}
                  </label>
                </td>
              </tr>
            }
          </tbody>
        </table>
      </sw-karte>

      @if (entwurf(); as f) {
        <sw-karte [titel]="t(f.id ? 'konzepte.bearbeiten' : 'konzepte.neu')">
          <form
            swAenderungen
            (ngSubmit)="speichern(f)"
            (input)="zeichnen()"
            (change)="zeichnen()"
            data-test="konzept-form"
          >
            <label class="feld">
              {{ t('konzepte.name') }}
              <input name="name" required maxlength="100" [(ngModel)]="f.name" />
            </label>
            <label class="feld">
              {{ t('konzepte.beschreibung') }}
              <textarea
                name="beschreibung"
                maxlength="2000"
                [(ngModel)]="f.beschreibung"
              ></textarea>
            </label>

            <fieldset>
              <legend>{{ t('konzepte.geltung') }}</legend>
              <label>
                <input type="radio" name="geltung" value="bereich" [(ngModel)]="f.geltung" />
                {{ t('konzepte.geltung_bereich') }}
              </label>
              <label>
                <input type="radio" name="geltung" value="gewaesser" [(ngModel)]="f.geltung" />
                {{ t('konzepte.geltung_gewaesser') }}
              </label>
              <p class="hinweis">{{ t('konzepte.klick_hinweis') }}</p>
              <label class="feld">
                {{ t('konzepte.klick_ziel') }}
                <select name="ziel" [ngModel]="ziel()" (ngModelChange)="ziel.set($event)">
                  @if (f.geltung === 'bereich') {
                    <option value="bereich">{{ t('konzepte.ziel_bereich') }}</option>
                  } @else {
                    <option value="a">{{ t('konzepte.ziel_a') }}</option>
                    <option value="b">{{ t('konzepte.ziel_b') }}</option>
                  }
                  @for (e of f.elemente; track e.id; let i = $index) {
                    @if (braucht.punkte(e.art)) {
                      <option [value]="e.id">
                        {{ i + 1 }}. {{ t('konzepte.art_' + e.art) }} {{ e.name }}
                      </option>
                    }
                  }
                </select>
              </label>
              <sw-konzept-vorschau [einstellungen]="lage.value()" (klick)="klick(f, $event)" />
              @if (f.geltung === 'bereich') {
                <label class="feld">
                  {{ t('konzepte.eckpunkte') }}
                  <textarea
                    name="bereich"
                    rows="4"
                    data-test="bereich"
                    [(ngModel)]="f.bereich"
                  ></textarea>
                </label>
              } @else {
                <label class="feld">
                  A
                  <input name="a" data-test="punkt-a" [(ngModel)]="f.a" />
                </label>
                <label class="feld">
                  B
                  <input name="b" data-test="punkt-b" [(ngModel)]="f.b" />
                </label>
                <label class="feld">
                  {{ t('konzepte.puffer') }}
                  <input
                    name="puffer"
                    type="number"
                    min="10"
                    max="2000"
                    step="10"
                    [(ngModel)]="f.puffer"
                  />
                </label>
                <button
                  type="button"
                  data-test="abschnitt"
                  [disabled]="rechnet()"
                  (click)="abschnittBerechnen(f)"
                >
                  {{ t(rechnet() ? 'konzepte.rechnet' : 'konzepte.abschnitt_berechnen') }}
                </button>
                @if (f.km !== null && f.linien.length) {
                  <p data-test="km">{{ t('konzepte.abschnitt_km', { km: f.km }) }}</p>
                }
              }
            </fieldset>

            <fieldset>
              <legend>{{ t('konzepte.einsatztypen') }}</legend>
              <p class="hinweis">{{ t('konzepte.einsatztypen_hinweis') }}</p>
              <div class="wahl">
                @for (ty of daten.value()?.typen ?? []; track ty.einsatztypId) {
                  <label>
                    <input
                      type="checkbox"
                      [checked]="f.einsatztypen.includes(ty.einsatztypId)"
                      (change)="f.einsatztypen = umschalten(f.einsatztypen, ty.einsatztypId)"
                    />
                    <span translate="no">{{ ty.name }}</span>
                  </label>
                }
              </div>
              <label class="feld">
                {{ t('konzepte.verhalten') }}
                <select name="verhalten" [(ngModel)]="f.verhalten">
                  <option value="">{{ t('konzepte.verhalten_typ') }}</option>
                  @for (v of verhaltenListe; track v) {
                    <option [value]="v">{{ t('konzepte.verhalten_' + v) }}</option>
                  }
                </select>
              </label>
            </fieldset>

            <fieldset data-test="elemente">
              <legend>{{ t('konzepte.elemente') }}</legend>
              @for (e of f.elemente; track e.id; let i = $index) {
                <div class="element">
                  <div class="kopf">
                    <b>{{ i + 1 }}. {{ t('konzepte.art_' + e.art) }}</b>
                    <label>
                      <input type="checkbox" [name]="'vor' + e.id" [(ngModel)]="e.vorausgewaehlt" />
                      {{ t('konzepte.vorausgewaehlt') }}
                    </label>
                    <button type="button" class="gefahr" (click)="elementEntfernen(f, i)">
                      {{ t('allgemein.loeschen') }}
                    </button>
                  </div>
                  @if (braucht.name(e.art)) {
                    <label class="feld">
                      {{ t('konzepte.element_name') }}
                      <input [name]="'name' + e.id" maxlength="80" [(ngModel)]="e.name" />
                    </label>
                  }
                  @if (braucht.symbol(e.art)) {
                    <label class="feld">
                      {{ t('lage.symbol') }}
                      <select [name]="'sym' + e.id" [(ngModel)]="e.symbol">
                        <option [ngValue]="null">{{ t('lage.ohne_symbol') }}</option>
                        @for (s of lage.value()?.symbole ?? []; track s.schluessel) {
                          <option [ngValue]="s.schluessel" translate="no">{{ s.name }}</option>
                        }
                      </select>
                    </label>
                  }
                  @if (braucht.farbe(e.art)) {
                    <label class="feld">
                      {{ t('konzepte.farbe') }}
                      <input
                        type="color"
                        [name]="'farbe' + e.id"
                        [ngModel]="e.farbe ?? '#ff4d2e'"
                        (ngModelChange)="e.farbe = $event"
                      />
                    </label>
                  }
                  @if (braucht.punkte(e.art)) {
                    <label class="feld">
                      {{ t(braucht.mehrerePunkte(e.art) ? 'konzepte.eckpunkte' : 'konzepte.ort') }}
                      <textarea
                        [name]="'pkt' + e.id"
                        [rows]="braucht.mehrerePunkte(e.art) ? 3 : 1"
                        [(ngModel)]="e.punkte"
                      ></textarea>
                    </label>
                  }
                  @if (braucht.extern(e.art)) {
                    <label class="feld">
                      {{ t('konzepte.vorlage') }}
                      <select [name]="'vorl' + e.id" [(ngModel)]="e.vorlageId">
                        <option [ngValue]="null">–</option>
                        @for (v of daten.value()?.vorlagen ?? []; track v.id) {
                          <option [ngValue]="v.id" translate="no">{{ v.name }}</option>
                        }
                      </select>
                    </label>
                    <label class="feld">
                      {{ t('konzepte.kuerzel') }}
                      <input [name]="'kz' + e.id" maxlength="6" [(ngModel)]="e.kuerzel" />
                    </label>
                  }
                  @if (braucht.text(e.art)) {
                    <label class="feld">
                      {{ t(e.art === 'posten' ? 'konzepte.auftrag' : 'konzepte.text') }}
                      <textarea
                        [name]="'txt' + e.id"
                        maxlength="500"
                        [(ngModel)]="e.text"
                      ></textarea>
                    </label>
                  }
                  @if (braucht.spezialrolle(e.art)) {
                    <label class="feld">
                      {{ t('konzepte.spezialrolle') }}
                      <select [name]="'sr' + e.id" [(ngModel)]="e.spezialrolleId">
                        <option [ngValue]="null">–</option>
                        @for (s of daten.value()?.spezialrollen ?? []; track s.id) {
                          <option [ngValue]="s.id" translate="no">{{ s.name }}</option>
                        }
                      </select>
                    </label>
                  }
                  @if (braucht.zuteilung(e.art)) {
                    <label>
                      <input
                        type="checkbox"
                        [name]="'rs' + e.id"
                        [disabled]="!e.spezialrolleId"
                        [(ngModel)]="e.rolleSetzen"
                      />
                      {{ t('konzepte.rolle_setzen') }}
                    </label>
                    <label class="feld">
                      {{ t('konzepte.fahrzeug') }}
                      <input [name]="'fz' + e.id" maxlength="60" [(ngModel)]="e.fahrzeug" />
                    </label>
                    <details>
                      <summary>
                        {{ t('konzepte.personen', { anzahl: e.personen.length }) }}
                      </summary>
                      <div class="wahl">
                        @for (p of daten.value()?.personen ?? []; track p.id) {
                          <label>
                            <input
                              type="checkbox"
                              [checked]="e.personen.includes(p.id)"
                              (change)="e.personen = umschalten(e.personen, p.id)"
                            />
                            <span translate="no">{{ p.name }}</span>
                          </label>
                        }
                      </div>
                    </details>
                  }
                  @if (braucht.gruppen(e.art)) {
                    <details [open]="e.art === 'nachbieten'">
                      <summary>{{ t('konzepte.gruppen', { anzahl: e.gruppen.length }) }}</summary>
                      <div class="wahl">
                        @for (g of daten.value()?.gruppen ?? []; track g.id) {
                          <label>
                            <input
                              type="checkbox"
                              [checked]="e.gruppen.includes(g.id)"
                              (change)="e.gruppen = umschalten(e.gruppen, g.id)"
                            />
                            <span translate="no">{{ g.name }}</span>
                          </label>
                        }
                      </div>
                    </details>
                  }
                </div>
              }
              <label class="feld">
                {{ t('konzepte.element_neu') }}
                <select
                  name="neuArt"
                  data-test="element-neu"
                  [ngModel]="null"
                  (ngModelChange)="elementNeu(f, $event)"
                >
                  <option [ngValue]="null">–</option>
                  @for (a of arten; track a) {
                    <option [ngValue]="a">{{ t('konzepte.art_' + a) }}</option>
                  }
                </select>
              </label>
            </fieldset>

            @if (ungueltig()) {
              <sw-meldung>{{ t('konzepte.koordinaten_ungueltig') }}</sw-meldung>
            }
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
    .element {
      border: 1px solid var(--rand, #ccc);
      border-radius: 0.5rem;
      padding: 0.5rem;
      margin-bottom: 0.5rem;
    }
    .element .kopf {
      display: flex;
      gap: 0.75rem;
      align-items: center;
      flex-wrap: wrap;
    }
    .element .kopf label {
      display: inline;
    }
    .quellen {
      display: grid;
      gap: 0.25rem;
      max-height: 18rem;
      overflow: auto;
    }
    .quelle {
      text-align: left;
      display: grid;
    }
    tr.inaktiv b {
      opacity: 0.6;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KonzepteVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly netze = inject(Gewaessernetze);
  private readonly vorschau = viewChild(KonzeptVorschau);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly umschalten = umschalten;
  protected readonly braucht = braucht;
  protected readonly arten = ARTEN;
  protected readonly verhaltenListe = VERHALTEN;
  protected readonly entwurf = signal<Konzeptentwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly quellen = signal<KonzeptquelleDto[] | null>(null);
  protected readonly ziel = signal<Klickziel>('bereich');
  protected readonly rechnet = signal(false);
  protected readonly ungueltig = signal(false);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(konzepteAbfragen, { mandant }),
  });

  /** Grundkarten und Symbole für Vorschau und Formular. */
  protected readonly lage = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(lageeinstellungenAbfragen, { mandant }),
  });

  protected readonly konzepte = computed(() => this.daten.value()?.konzepte ?? []);

  private oeffnen(f: Konzeptentwurf): void {
    this.ungueltig.set(false);
    this.ziel.set(f.geltung === 'bereich' ? 'bereich' : 'a');
    this.entwurf.set(f);
    setTimeout(() => this.vorschau()?.zeichnen(f, true));
  }

  protected neu(): void {
    this.quellen.set(null);
    this.oeffnen(neuerEntwurf());
  }

  protected bearbeiten(k: KonzeptDto): void {
    this.oeffnen(konzeptEntwurf(k));
  }

  protected zeichnen(): void {
    const f = this.entwurf();
    if (f) {
      this.vorschau()?.zeichnen(f);
    }
  }

  /** Klick auf die Vorschaukarte: setzt A/B bzw. hängt einen Punkt an Bereich oder Element. */
  protected klick(f: Konzeptentwurf, p: LL): void {
    const zeile = `${p.lat}, ${p.lon}`;
    const z = this.ziel();
    const anhaengen = (alt: string) => (alt.trim() ? alt.trimEnd() + '\n' : '') + zeile;
    if (z === 'a' || z === 'b') {
      f[z] = zeile;
      f.linien = [];
      f.km = null;
    } else if (z === 'bereich') {
      f.bereich = anhaengen(f.bereich);
    } else {
      const e = f.elemente.find((x) => x.id === z);
      if (e) {
        e.punkte = braucht.mehrerePunkte(e.art) ? anhaengen(e.punkte) : zeile;
      }
    }
    this.entwurf.set({ ...f });
    this.zeichnen();
  }

  /** Berechnet den Abschnitt A–B über das Gewässernetz (KZ-02). */
  protected async abschnittBerechnen(f: Konzeptentwurf): Promise<void> {
    const a = punktLesen(f.a);
    const b = punktLesen(f.b);
    if (!a || !b) {
      this.aktion.meldung.set({ text: 'konzepte.ab_fehlt', fehler: true });
      return;
    }
    const A = { lat: a[0], lon: a[1] };
    const B = { lat: b[0], lon: b[1] };
    this.rechnet.set(true);
    await this.aktion.ausfuehren(null, async () => {
      const netz = await this.netze.rechteck(...rechteckUm(A, B));
      const r = abschnitt(netz, A, B);
      if (!r) {
        this.aktion.meldung.set({ text: 'konzepte.kein_abschnitt', fehler: true });
        return;
      }
      f.linien = r.linien;
      f.km = r.km;
      this.entwurf.set({ ...f });
      this.vorschau()?.zeichnen(f, true);
    });
    this.rechnet.set(false);
  }

  protected elementNeu(f: Konzeptentwurf, art: Elementart | null): void {
    if (!art) {
      return;
    }
    const e = neuesElement(art);
    f.elemente = [...f.elemente, e];
    if (braucht.punkte(art)) {
      this.ziel.set(e.id);
    }
    this.entwurf.set({ ...f });
  }

  protected elementEntfernen(f: Konzeptentwurf, i: number): void {
    f.elemente = f.elemente.filter((_, j) => j !== i);
    this.entwurf.set({ ...f });
    this.zeichnen();
  }

  protected async speichern(f: Konzeptentwurf): Promise<void> {
    const body = konzeptAnfrage(f);
    this.ungueltig.set(!body);
    if (!body) {
      return;
    }
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        f.id
          ? this.api.invoke(konzeptAendern, { mandant, id: f.id, body })
          : this.api.invoke(konzeptAnlegen, { mandant, body }),
      )
    ) {
      this.entwurf.set(null);
      this.daten.reload();
    }
  }

  protected async typSpeichern(ty: KonzepttypDto, verhalten: string, anschluss: boolean) {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(konzepttypSpeichern, {
          mandant: this.kontext.kennung(),
          einsatztypId: ty.einsatztypId,
          body: { verhalten, anschluss },
        }),
      )
    ) {
      this.daten.reload();
    }
  }

  protected async aktivSetzen(k: KonzeptDto, aktiv: boolean): Promise<void> {
    if (
      await this.aktion.ausfuehren(null, () =>
        this.api.invoke(konzeptAktivSetzen, {
          mandant: this.kontext.kennung(),
          id: k.id,
          body: { aktiv },
        }),
      )
    ) {
      this.daten.reload();
    }
  }

  protected async verschieben(k: KonzeptDto, richtung: number): Promise<void> {
    if (
      await this.aktion.ausfuehren(null, () =>
        this.api.invoke(konzeptVerschieben, {
          mandant: this.kontext.kennung(),
          id: k.id,
          body: { richtung },
        }),
      )
    ) {
      this.daten.reload();
    }
  }

  protected async kopieren(k: KonzeptDto): Promise<void> {
    if (
      await this.aktion.ausfuehren('konzepte.kopiert', () =>
        this.api.invoke(konzeptKopieren, { mandant: this.kontext.kennung(), id: k.id }),
      )
    ) {
      this.daten.reload();
    }
  }

  /** Zweiter Klick löscht. */
  protected async loeschen(k: KonzeptDto): Promise<void> {
    if (this.nachfrage() !== k.id) {
      this.nachfrage.set(k.id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('konzepte.geloescht', () =>
        this.api.invoke(konzeptLoeschen, { mandant: this.kontext.kennung(), id: k.id }),
      )
    ) {
      this.daten.reload();
    }
  }

  protected async quellenZeigen(): Promise<void> {
    if (this.quellen()) {
      this.quellen.set(null);
      return;
    }
    await this.aktion.ausfuehren(null, async () =>
      this.quellen.set(
        await this.api.invoke(konzeptquellenAbfragen, { mandant: this.kontext.kennung() }),
      ),
    );
  }

  /** «Aus Einsatz übernehmen» (KZ-10): Lage eines Einsatzes als neuer Entwurf. */
  protected async uebernehmen(e: KonzeptquelleDto): Promise<void> {
    await this.aktion.ausfuehren(null, async () => {
      const d = await this.api.invoke(konzeptAusEinsatz, {
        mandant: this.kontext.kennung(),
        einsatzId: e.id,
      });
      this.quellen.set(null);
      this.oeffnen(entwurfAus(d));
    });
  }
}
