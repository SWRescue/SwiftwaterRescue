import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  resource,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import * as L from 'leaflet';
// KA-04: Drehung der Karte; braucht das globale L, das Leaflet 1.x setzt.
import 'leaflet-rotate';
import { Api } from '../../core/api/generiert/api';
import { RettlingDto } from '../../core/api/generiert/models/rettling-dto';
import { lageAbfragen } from '../../core/api/generiert/fn/einsatz/lage-abfragen';
import { partnerlageAbfragen } from '../../core/api/generiert/fn/einsatz/partnerlage-abfragen';
import { PartnerlageDto } from '../../core/api/generiert/models/partnerlage-dto';
import { helikopterAbfragen } from '../../core/api/generiert/fn/mittel/helikopter-abfragen';
import { helikopterSchalten } from '../../core/api/generiert/fn/mittel/helikopter-schalten';
import { fahrzeugeImEinsatz } from '../../core/api/generiert/fn/mittel/fahrzeuge-im-einsatz';
import { fahrzeugImEinsatzVerladen } from '../../core/api/generiert/fn/mittel/fahrzeug-im-einsatz-verladen';
import { FahrzeugLageDto } from '../../core/api/generiert/models/fahrzeug-lage-dto';
import { einsatzMessstationenAbfragen } from '../../core/api/generiert/fn/sicherheit/einsatz-messstationen-abfragen';
import { fliessvorhersageAbfragen } from '../../core/api/generiert/fn/sicherheit/fliessvorhersage-abfragen';
import { fliessgeschwindigkeitenAbfragen } from '../../core/api/generiert/fn/sicherheit/fliessgeschwindigkeiten-abfragen';
import { kennlinieAbfragen } from '../../core/api/generiert/fn/sicherheit/kennlinie-abfragen';
import { KennlinieDto } from '../../core/api/generiert/models/kennlinie-dto';
import { Fliess, Kennlinie } from '../umwelt/fliess';
import { LuftfahrzeugDto } from '../../core/api/generiert/models/luftfahrzeug-dto';
import { MessstationDto } from '../../core/api/generiert/models/messstation-dto';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { DemoModus } from '../../core/demo/demo-modus';
import { Sicherheitsleiste } from '../sicherheit/sicherheitsleiste';
import { Sicherheitsstand, wasserzeitChips } from '../sicherheit/sicherheitsstand';
import { Wasserzeit } from '../sicherheit/wasserzeit';
import { Pegel, neueWarnungen, stationText, warnungText } from '../umwelt/pegel';
import { standortUebernehmen } from '../../core/api/generiert/fn/lage-verwaltung/standort-uebernehmen';
import { objektkachelAbfragen } from '../../core/api/generiert/fn/geodaten/objektkachel-abfragen';
import { abschnitteMarkieren } from '../../core/api/generiert/fn/lage/abschnitte-markieren';
import { absucheAbfragen } from '../../core/api/generiert/fn/lage/absuche-abfragen';
import { festeStandorteAbfragen } from '../../core/api/generiert/fn/lage/feste-standorte-abfragen';
import { fliessgeschwindigkeitSetzen } from '../../core/api/generiert/fn/lage/fliessgeschwindigkeit-setzen';
import { flusssperrenSetzen } from '../../core/api/generiert/fn/lage/flusssperren-setzen';
import { lagebildAbfragen } from '../../core/api/generiert/fn/lage/lagebild-abfragen';
import { einsaetzeAbfragen } from '../../core/api/generiert/fn/einsatz/einsaetze-abfragen';
import { fundortSetzen } from '../../core/api/generiert/fn/einsatz/fundort-setzen';
import { standortMelden } from '../../core/api/generiert/fn/einsatz/standort-melden';
import { suchgebietErreicht } from '../../core/api/generiert/fn/einsatz/suchgebiet-erreicht';
import { markierungEntfernen } from '../../core/api/generiert/fn/lage/markierung-entfernen';
import { markierungSetzen } from '../../core/api/generiert/fn/lage/markierung-setzen';
import { plsEntfernen } from '../../core/api/generiert/fn/lage/pls-entfernen';
import { plsSetzen } from '../../core/api/generiert/fn/lage/pls-setzen';
import { rettlingPlsEntfernen } from '../../core/api/generiert/fn/lage/rettling-pls-entfernen';
import { rettlingPlsSetzen } from '../../core/api/generiert/fn/lage/rettling-pls-setzen';
import { FesterStandortDto } from '../../core/api/generiert/models/fester-standort-dto';
import { Lageform } from '../../core/api/generiert/models/lageform';
import { MarkierungDto } from '../../core/api/generiert/models/markierung-dto';
import { ObjektDto } from '../../core/api/generiert/models/objekt-dto';
import { neuLaden } from '../../core/echtzeit/neu-laden';
import { EchtzeitService } from '../../core/echtzeit/echtzeit.service';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import {
  Absuchedaten,
  LL,
  Suchgebiet,
  UFER_M,
  absucheZusammenfassung,
  abdeckungRechnen,
  abschnitte,
  abstandSuchgebiet,
  distanz,
  fangen,
  flussweg,
  graph,
  korridor,
  netzWunsch,
  strecken,
  suchgebiet,
  imSuchgebiet,
  gms,
  koordinatenText,
  kompassRichtung,
  KOORDINATENSYSTEME,
  lv95Text,
  navigationsLink,
} from '../lage/geo';
import { Gewaessernetze, schluessel } from '../lage/gewaessernetze';
import { esc, farbeOk, grundkarte } from '../lage/grundkarte';
import { naviZiele } from '../lage/uebersichtskarte';
import { Einheiten, geschwindigkeitText, nachMs, vonMs } from '../../core/einheiten/einheiten';
import { posten, quellen, rettlingName, sperren } from '../lage/quellen';
import { Funk } from '../funk/funk';
import { ExterneDokumente } from '../dokumente/externe-dokumente';
import { Fotos } from '../dokumente/fotos';
import { fotosAbfragen } from '../../core/api/generiert/fn/dokumente/fotos-abfragen';
import { FotoDto } from '../../core/api/generiert/models/foto-dto';
import { ChecklistenFenster } from '../checklisten/checklisten-fenster';
import { UebungFenster } from '../planungen/uebung-fenster';
import { ARTEN, elementOrt, elementTitel } from '../planungen/uebungselemente';
import { uebungsstandAbfragen } from '../../core/api/generiert/fn/planungen/uebungsstand-abfragen';
import { einsatzkonzepteAbfragen } from '../../core/api/generiert/fn/konzepte/einsatzkonzepte-abfragen';
import { konzeptAnschluss } from '../../core/api/generiert/fn/konzepte/konzept-anschluss';
import { EinsatzkonzepteDto } from '../../core/api/generiert/models/einsatzkonzepte-dto';
import { KonzepteFenster } from '../konzepte/konzepte-fenster';
import { unwetterAbfragen } from '../../core/api/generiert/fn/sicherheit/unwetter-abfragen';
import { einsatzUnwetterAbfragen } from '../../core/api/generiert/fn/sicherheit/einsatz-unwetter-abfragen';
import { UnwetterwarnungDto } from '../../core/api/generiert/models/unwetterwarnung-dto';
import { PegelwarnungDto } from '../../core/api/generiert/models/pegelwarnung-dto';
import {
  UNWETTER_TYPEN,
  Unwetter,
  Unwetterwarnung,
  unwetterFarbe,
  unwetterKuenftig,
  unwetterText,
} from '../umwelt/unwetter';
import { besetzung, erreicht } from '../konzepte/konzepte';
import { einsatzMerken } from './einsatzwahl';
import { telLink } from './telefon';
import { MarkierungenFenster, PlsEintrag } from './markierungen-fenster';
import { standortAbschnitte } from './markierungsliste';
import { Einsatz } from './einsatz';
import { LagebildFenster, Linienzug } from './lagebild-fenster';
import { AssistentFenster } from '../assistent/assistent-fenster';
import { OeffentlichSchalter } from '../oeffentlich/oeffentlich-schalter';

type Fenster =
  | 'menue'
  | 'ansicht'
  | 'einsatz'
  | 'auswahl'
  | 'pls'
  | 'fliess'
  | 'markierung'
  | 'distanz'
  | 'gebiet'
  | 'wasserzeit'
  | 'pegel'
  | 'funk'
  | 'fotos'
  | 'dokumente'
  | 'checklisten'
  | 'uebung'
  | 'konzepte'
  | 'lagebild'
  | 'assistent'
  | 'oeffentlich'
  | 'partner'
  | 'unwetter'
  | 'kraefte'
  | 'rettlinge'
  | 'nachrichten'
  | 'markierungen';
type Modus =
  | { art: 'pls'; rettlingId: string | null; zeit: string | null }
  | { art: 'markierung'; punkte: LL[] }
  | { art: 'distanz'; a: LL | null }
  | { art: 'standort' }
  | { art: 'fundort'; rettlingId: string };
type Auswahl =
  | { art: 'markierung'; m: MarkierungDto }
  | { art: 'standort'; f: FesterStandortDto }
  | { art: 'objekt'; o: ObjektDto }
  | {
      art: 'person';
      name: string;
      p: LL;
      zeit: string | null;
      kontoId?: string | null;
      externId?: string | null;
      rettlingId?: string | null;
    }
  | { art: 'station'; s: MessstationDto }
  | { art: 'unwetter'; w: UnwetterwarnungDto }
  | { art: 'heli'; h: LuftfahrzeugDto }
  | { art: 'fahrzeug'; f: FahrzeugLageDto }
  | {
      art: 'strecke';
      keys: string[];
      laenge: number;
      abgesucht: boolean;
      zeit: number | null;
      konto: string | null;
    };
type Ebene =
  | 'gebiet'
  | 'absuche'
  | 'markierungen'
  | 'standorte'
  | 'personen'
  | 'objekte'
  | 'pegel'
  | 'helikopter'
  | 'fahrzeuge'
  | 'fotos'
  | 'partner'
  | 'unwetter';

const EBENEN: Ebene[] = [
  'gebiet',
  'absuche',
  'markierungen',
  'standorte',
  'personen',
  'objekte',
  'pegel',
  'helikopter',
  'fahrzeuge',
  'fotos',
  'partner',
  'unwetter',
];
/** Ansicht-Gruppen mit Unterliste (UW-10). */
type Gruppe = 'partner' | 'unwetter';
const GEBIET = '#ff4d2e';
const sek = (iso: string) => Math.floor(Date.parse(iso) / 1000);
const symbolOk = (s: string | null | undefined) => !!s && /^[a-z0-9-]{1,40}$/.test(s);
/** Richtungskegel (KA-17): Spitze im Mittelpunkt, nach oben (Norden) offen, nach aussen verblassend. */
const KEGEL_SVG =
  '<svg viewBox="0 0 80 80" width="80" height="80" aria-hidden="true">' +
  '<defs><radialGradient id="sw-kegel-v" cx="40" cy="40" r="40" gradientUnits="userSpaceOnUse">' +
  '<stop offset="0" stop-color="#1a73e8" stop-opacity=".55"/>' +
  '<stop offset="1" stop-color="#1a73e8" stop-opacity="0"/></radialGradient></defs>' +
  '<path d="M40 40 L22 4 A40 40 0 0 1 58 4 Z" fill="url(#sw-kegel-v)"/></svg>';
const gemerkt = (k: string, std: string) => {
  try {
    return localStorage.getItem(k) ?? std;
  } catch {
    return std;
  }
};
/** Kreis (Rückfall des Suchgebiets) als Linienzug mit 36 Punkten; r in Metern. */
export const kreisLinie = (k: { lat: number; lon: number; r: number }): Linienzug =>
  Array.from({ length: 37 }, (_, i) => {
    const w = (i * 10 * Math.PI) / 180;
    return [
      k.lat + (k.r * Math.cos(w)) / 111320,
      k.lon + (k.r * Math.sin(w)) / (111320 * Math.cos((k.lat * Math.PI) / 180)),
    ];
  });
const merken = (k: string, v: string) => {
  try {
    localStorage.setItem(k, v);
  } catch {
    // privater Modus
  }
};

/**
 * Einsatz-App mit Karte im Vollbild (KA-01, ADR 0020): Suchgebiet entlang des Gewässers, PLS, Markierungen, feste Standorte,
 * Einsatzkräfte, abgesuchte Strecken, Flussdistanz und Objekte am Gewässer. Alle Bedienelemente liegen im Menü ☰ und in
 * Seitenfenstern; die Einsatzansicht (Annahme, Nachrichten, Rettlinge, Log) ist ein Seitenfenster.
 */
import { FarbschemaService } from '../../shared/farbschema/farbschema.service';
import { bildschirmWachHalten } from '../../shared/farbschema/wachhalten';
@Component({
  selector: 'sw-lagekarte',
  imports: [
    MarkierungenFenster,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    DecimalPipe,
    RouterLink,
    Meldung,
    Einsatz,
    Sicherheitsleiste,
    Wasserzeit,
    Pegel,
    Fliess,
    Kennlinie,
    Funk,
    Fotos,
    ChecklistenFenster,
    UebungFenster,
    KonzepteFenster,
    ExterneDokumente,
    LagebildFenster,
    AssistentFenster,
    OeffentlichSchalter,
    Unwetter,
    Unwetterwarnung,
  ],
  providers: [Gewaessernetze, Sicherheitsstand],
  template: `
    <div class="karte" #karte data-test="karte"></div>
    <ng-container *transloco="let t">
      <div class="knoepfe">
        <button
          class="fab"
          data-test="menue"
          [attr.aria-expanded]="fenster() === 'menue'"
          [attr.aria-label]="t('lage.menue')"
          (click)="umschalten('menue')"
        >
          ☰
        </button>
        <button
          class="fab"
          [attr.aria-expanded]="fenster() === 'ansicht'"
          [attr.aria-label]="t('lage.ansicht')"
          [title]="t('lage.ansicht')"
          (click)="umschalten('ansicht')"
        >
          ▦
        </button>
        <button
          class="fab"
          data-test="einsatz-fenster"
          [attr.aria-expanded]="fenster() === 'einsatz'"
          [title]="t('lage.einsatz')"
          (click)="umschalten('einsatz')"
        >
          {{ t('lage.einsatz') }}
        </button>
      </div>

      @if (lage.value(); as l) {
        <div class="kartenknoepfe" data-test="kartenknoepfe">
          @if (!knoepfeZu()) {
            <button
              class="fab"
              data-test="kraefte-fenster"
              [attr.aria-expanded]="fenster() === 'kraefte'"
              [title]="t('lage.kraefte')"
              (click)="umschalten('kraefte')"
            >
              👥<span class="zahl">{{ l.einsatzkraefte.length }}</span>
            </button>
            @if (an('res')) {
              <button
                class="fab"
                data-test="rettlinge-fenster"
                [attr.aria-expanded]="fenster() === 'rettlinge'"
                [title]="t('einsatz.rettlinge')"
                (click)="umschalten('rettlinge')"
              >
                🛟
                @if (zaehler().vermisst) {
                  <span class="zahl rot">{{ zaehler().vermisst }}</span>
                }
              </button>
            }
            @if (an('msg') && l.ich.nachrichtenLesen) {
              <button
                class="fab"
                data-test="nachrichten-fenster"
                [attr.aria-expanded]="fenster() === 'nachrichten'"
                [title]="t('lage.nachrichten')"
                (click)="umschalten('nachrichten')"
              >
                ✉
                @if (zaehler().ungelesen) {
                  <span class="zahl rot">{{ zaehler().ungelesen }}</span>
                }
              </button>
            }
          }
          <button
            class="fab klein"
            data-test="knoepfe-zu"
            [attr.aria-expanded]="!knoepfeZu()"
            [title]="t(knoepfeZu() ? 'lage.knoepfe_auf' : 'lage.knoepfe_zu')"
            (click)="knoepfeUmschalten()"
          >
            {{ knoepfeZu() ? '‹' : '›' }}
            @if (knoepfeZu() && zaehler().vermisst + zaehler().ungelesen) {
              <span class="zahl rot">{{ zaehler().vermisst + zaehler().ungelesen }}</span>
            }
          </button>
        </div>
      }

      @if (lage.value()?.einsatz?.aufzeichnung; as a) {
        @if (a !== 'Aus') {
          <div class="aufzeichnung-hinweis" role="status" data-test="aufzeichnung-hinweis">
            {{ t('aufzeichnung.stand_' + a) }}
          </div>
        }
      }
      @if (!modus() && fenster() !== 'unwetter' && unwetterEinsatz.value()?.betroffen?.length) {
        <div class="leiste unwetter-hinweis" role="status" data-test="unwetter-hinweis">
          <span
            >⚠
            {{
              t('unwetter.hinweis', {
                anzahl: unwetterEinsatz.value()!.betroffen.length,
                stufe: unwetterHoechste(),
              })
            }}</span
          >
          <button class="primaer" (click)="fenster.set('unwetter')">
            {{ t('unwetter.ansehen') }}
          </button>
        </div>
      }
      @if (!modus() && fenster() !== 'pegel' && pegelNeu().length) {
        <div class="leiste pegel-hinweis" role="status" data-test="pegel-hinweis">
          <span
            >🌊
            <b translate="no">{{ pegelNeu()[0].name }}</b>
            {{ pegelText(pegelNeu()[0]) }}</span
          >
          <button class="primaer" (click)="fenster.set('pegel')">
            {{ t('unwetter.ansehen') }}
          </button>
        </div>
      }
      @if (!modus() && fenster() !== 'konzepte' && vorschlaege().length) {
        <div class="leiste" role="status" data-test="konzept-vorschlag">
          <span>{{
            t('konzepte.vorschlag_hinweis', {
              name: vorschlaege()[0].name,
              anzahl: vorschlaege().length,
            })
          }}</span>
          <button class="primaer" (click)="fenster.set('konzepte')">
            {{ t('konzepte.ansehen') }}
          </button>
        </div>
      }
      @if (modus(); as m) {
        <div class="leiste" role="status" data-test="modus">
          @switch (m.art) {
            @case ('pls') {
              <span>{{ t('lage.pls_tippen') }}</span>
            }
            @case ('markierung') {
              <span>{{
                t(form === 'Punkt' ? 'lage.punkt_tippen' : 'lage.punkte_tippen', {
                  n: m.punkte.length,
                })
              }}</span>
              @if (form !== 'Punkt') {
                <button [disabled]="!m.punkte.length" (click)="punktZurueck()">
                  {{ t('lage.zurueck') }}
                </button>
                <button
                  class="primaer"
                  [disabled]="m.punkte.length < (form === 'Linie' ? 2 : 3) || aktion.laeuft()"
                  (click)="markierungSpeichern(m.punkte)"
                >
                  {{ t('lage.fertig') }}
                </button>
              }
            }
            @case ('distanz') {
              <span>{{ t(m.a ? 'lage.distanz_b' : 'lage.distanz_a') }}</span>
            }
            @case ('standort') {
              <span>{{ t('lage.standort_tippen') }}</span>
            }
            @case ('fundort') {
              <span>{{ t('lage.fundort_tippen') }}</span>
            }
          }
          <button (click)="modusEnde()">{{ t('allgemein.abbrechen') }}</button>
        </div>
      }

      @if (aktion.meldung(); as m) {
        <div class="meldung-oben">
          <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
        </div>
      }

      @if (nichtAngenommen()) {
        <button class="hinweis-oben" data-test="nicht-angenommen" (click)="fenster.set('einsatz')">
          {{ t('lage.nicht_angenommen') }}
        </button>
      }
      @if (eigeneWasserzeit(); as w) {
        <button
          class="wz-oben"
          [class]="'wz-oben stufe' + w.stufe"
          data-test="wasserzeit-eigen"
          (click)="fenster.set('wasserzeit')"
        >
          {{ t('sicherheit.wasserzeit') }} {{ w.text }}
        </button>
      }
      @if (folgen(); as f) {
        <div class="folgen-chip" data-test="folgen">
          {{ t('lage.folgen_aktiv', { name: kontoName(f) }) }}
          <button [attr.aria-label]="t('lage.folgen_ende')" (click)="folgen.set(null)">✕</button>
        </div>
      }

      @if (gebietText(); as g) {
        <button class="gebiet-hinweis" data-test="gebiet-hinweis" (click)="fenster.set('gebiet')">
          {{ g }}
        </button>
      }

      @if (fenster() && fenster() !== 'einsatz') {
        <aside class="fenster" role="dialog" [attr.aria-label]="t('lage.fenster.' + fenster())">
          <header>
            <b>{{ t('lage.fenster.' + fenster()) }}</b>
            <button [attr.aria-label]="t('allgemein.schliessen')" (click)="fenster.set(null)">
              ✕
            </button>
          </header>
          @switch (fenster()) {
            @case ('menue') {
              @if (lage.value(); as l) {
                <dl class="menuekopf" data-test="menuekopf">
                  <dt>{{ t('lage.kopf.alarm') }}</dt>
                  <dd>{{ l.einsatz.alarmzeit | date: 'dd.MM. HH:mm' }}</dd>
                  @if (bild.value()?.pls; as p) {
                    <dt>{{ t('lage.pls') }}</dt>
                    <dd>{{ p.zeit | date: 'dd.MM. HH:mm' }}</dd>
                  }
                  @if (an('area')) {
                    <dt>{{ t('lage.kopf.fliess') }}</dt>
                    <dd>{{ fliessText() ?? t('lage.kopf.fehlt') }}</dd>
                  }
                  @if (l.einsatz.aufzeichnung && l.einsatz.aufzeichnung !== 'Aus') {
                    <dt>{{ t('lage.kopf.aufzeichnung') }}</dt>
                    <dd>{{ t('aufzeichnung.stand_' + l.einsatz.aufzeichnung) }}</dd>
                  }
                </dl>
              }
              <nav class="menue" data-test="menueliste">
                <a routerLink="..">← {{ t('einsatz.titel') }}</a>
                <a routerLink="/hilfe/einsatz" target="_blank" data-test="menue-hilfe"
                  >? {{ t('hilfe.titel') }}</a
                >
                <button (click)="fenster.set('einsatz')">{{ t('lage.einsatz') }}</button>
                @if (andereEinsaetze().length) {
                  <label>
                    {{ t('lage.einsatz_wechseln') }}
                    <select
                      data-test="einsatz-wahl"
                      [ngModel]="id()"
                      (ngModelChange)="einsatzWechseln($event)"
                    >
                      @for (e of laufende(); track e.id) {
                        <option [value]="e.id" translate="no">
                          {{ e.typname }} · {{ e.meldung }}
                        </option>
                      }
                    </select>
                  </label>
                }
                @if (teilnehmend()) {
                  <button data-test="standort-hand" (click)="modusStart({ art: 'standort' })">
                    {{ t('lage.standort_hand') }}
                  </button>
                }
                @if (gebiet()) {
                  <button (click)="gebietZeigen()">{{ t('lage.gebiet_zeigen') }}</button>
                }
                @if (darfPls()) {
                  <button data-test="pls-fenster" (click)="fenster.set('pls')">
                    {{ t('lage.pls') }}
                  </button>
                }
                @if (an('area') && teilnehmend()) {
                  <button (click)="fliessVorbereiten()">{{ t('lage.fliess') }}</button>
                }
                @if (an('area') && leitung() && bild.value(); as b) {
                  <button data-test="sperren" (click)="sperrenUmschalten(!b.flusssperren?.an)">
                    {{ t(b.flusssperren?.an ? 'lage.sperren_aus' : 'lage.sperren_an') }}
                  </button>
                }
                @if (an('poi') && leitung()) {
                  <button data-test="markierung-fenster" (click)="fenster.set('markierung')">
                    {{ t('lage.markierung_neu') }}
                  </button>
                }
                <button data-test="markierungen-fenster" (click)="fenster.set('markierungen')">
                  {{ t('lage.fenster.markierungen') }}
                </button>
                @if (an('wtime') || (an('dman') && leitung())) {
                  <button data-test="wasserzeit-fenster" (click)="fenster.set('wasserzeit')">
                    {{ t(an('wtime') ? 'sicherheit.wasserzeit' : 'sicherheit.totmann') }}
                  </button>
                }
                @if (an('voice') && (teilnehmend() || leitung())) {
                  <button data-test="funk-fenster" (click)="fenster.set('funk')">
                    {{ t('funk.titel') }}
                  </button>
                }
                @if (an('photos') && (teilnehmend() || leitung() || fotos.value()?.fotos?.length)) {
                  <button data-test="fotos-fenster" (click)="fenster.set('fotos')">
                    {{ t('fotos.titel') }}
                  </button>
                }
                @if (an('cc') && konzepte.value()?.konzepte?.length) {
                  <button data-test="konzepte-fenster" (click)="fenster.set('konzepte')">
                    {{ t('konzepte.titel') }}
                  </button>
                }
                @if (uebung.value()?.leitung) {
                  <button data-test="uebung-fenster" (click)="fenster.set('uebung')">
                    {{ t('uebung.titel') }}
                  </button>
                }
                @if (an('check') && teilnehmend()) {
                  <button data-test="checklisten-fenster" (click)="fenster.set('checklisten')">
                    {{ t('checklisten.titel') }}
                  </button>
                }
                @if (an('docs') && leitung()) {
                  <button data-test="dokumente-fenster" (click)="fenster.set('dokumente')">
                    {{ t('externedokumente.titel') }}
                  </button>
                }
                @if (an('sitrep') && leitung()) {
                  <button data-test="lagebild-fenster" (click)="fenster.set('lagebild')">
                    {{ t('lagebild.titel') }}
                  </button>
                }
                <sw-assistent
                  funktion="sit"
                  [einsatzId]="id()"
                  [nurKnopf]="true"
                  (geoeffnet)="fenster.set('assistent')"
                />
                @if (an('pub') && leitung() && !lage.value()?.einsatz?.beendet) {
                  <button data-test="oeffentlich-fenster" (click)="fenster.set('oeffentlich')">
                    {{ t('oeffentlich.titel') }}
                  </button>
                }
                @if (lage.value()?.gemeinsam) {
                  <button data-test="partner-fenster" (click)="fenster.set('partner')">
                    {{ t('foederation.partnerlage') }}
                  </button>
                }
                @if (an('meteo')) {
                  <button data-test="unwetter-fenster" (click)="fenster.set('unwetter')">
                    {{ t('unwetter.titel') }}
                  </button>
                }
                @if (an('hydro')) {
                  <button data-test="pegel-fenster" (click)="fenster.set('pegel')">
                    {{ t('umwelt.pegel') }}
                  </button>
                }
                @if (heli.value()?.schaltbar) {
                  <button data-test="heli-schalten" (click)="heliSchalten(!heli.value()!.an)">
                    {{ t(heli.value()!.an ? 'heli.aus' : 'heli.an') }}
                  </button>
                }
                @if (an('rd')) {
                  <button data-test="distanz" (click)="distanzStarten()">
                    {{ t('lage.distanz') }}
                  </button>
                }
                @if (eigenePos(); as e) {
                  <div class="mein-standort" data-test="mein-standort">
                    <b>{{ t('lage.mein_standort') }}</b>
                    <small>LV95 {{ lv95Text(e) }}</small>
                    <small>{{ gms(e) }}</small>
                    @if (koordinatensystem() !== 'lv95' && koordinatensystem() !== 'wgs84dms') {
                      <small>{{ koordinaten(e) }}</small>
                    }
                    <small class="hinweis">± {{ e.acc | number: '1.0-0' }} m</small>
                  </div>
                }
              </nav>
            }
            @case ('ansicht') {
              <label class="zeile">
                <input
                  type="checkbox"
                  [checked]="farbschemaDienst.handschuh()"
                  (change)="farbschemaDienst.handschuhSetzen($any($event.target).checked)"
                  data-test="ansicht-handschuh"
                />
                🧤 {{ t('farbschema.handschuh') }}
              </label>
              <label>
                {{ t('lage.grundkarte') }}
                <select [ngModel]="karteGewaehlt()" (ngModelChange)="karteWaehlen($event)">
                  @for (k of bild.value()?.einstellungen?.karten ?? []; track k.schluessel) {
                    <option [value]="k.schluessel">{{ k.name }}</option>
                  }
                </select>
              </label>
              @for (e of ebenen; track e) {
                @if (
                  (e !== 'partner' || lage.value()?.gemeinsam) &&
                  (e !== 'unwetter' || unwetterKarte.value())
                ) {
                  <div class="zeile gruppe">
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="sichtbar().has(e)"
                        (change)="ebeneUmschalten(e)"
                      />
                      {{ t('lage.ebene.' + e) }}
                    </label>
                    @if (e === 'partner' || e === 'unwetter') {
                      <button
                        class="link aufklappen"
                        [attr.data-test]="'aufklappen-' + e"
                        [attr.aria-expanded]="offen().has(e)"
                        [attr.aria-label]="t('lage.unterpunkte')"
                        (click)="aufklappen(e)"
                      >
                        {{ offen().has(e) ? '▾' : '▸' }}
                      </button>
                    }
                  </div>
                }
              }
              @if (offen().has('unwetter') && unwetterKarte.value(); as u) {
                <div class="unterliste" data-test="unwetter-typen">
                  @if (!u.erreichbar) {
                    <p class="hinweis">{{ t('unwetter.nicht_erreichbar') }}</p>
                  }
                  @for (ty of unwetterTypen(); track ty.typ) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="!unwetterAus().has(ty.typ)"
                        (change)="unwetterTypUmschalten(ty.typ)"
                      />
                      {{ t('unwetter.typ.' + ty.typ) }} ({{ ty.anzahl }})
                    </label>
                  }
                </div>
              }
              @if (offen().has('partner') && lage.value()?.gemeinsam) {
                <div class="unterliste">
                  @for (o of partner.value() ?? []; track o.organisation) {
                    <label class="zeile" data-test="partner-org">
                      <input
                        type="checkbox"
                        [checked]="!partnerAus().has(o.organisation)"
                        [disabled]="!!o.fehler"
                        (change)="partnerUmschalten(o.organisation)"
                      />
                      <span translate="no">{{ o.organisation }}</span>
                      @if (o.fehler) {
                        <small class="hinweis">{{ t('foederation.nicht_erreichbar') }}</small>
                      }
                    </label>
                  }
                </div>
              }
              @if (sichtbar().has('objekte') && zoom() < 13) {
                <p class="hinweis">{{ t('lage.objekte_zoom') }}</p>
              }
              @if (an('place')) {
                <label class="zeile">
                  <input
                    type="checkbox"
                    data-test="ansicht-standortnamen"
                    [checked]="standortNamen()"
                    (change)="standortNamenSetzen($any($event.target).checked)"
                  />
                  {{ t('lage.standort_namen') }}
                </label>
              }
              <label class="zeile">
                <input
                  type="checkbox"
                  data-test="ansicht-kegel"
                  [checked]="kegel()"
                  (change)="kegelSetzen($any($event.target).checked)"
                />
                {{ t('lage.richtungskegel') }}
              </label>
              <label>
                {{ t('lage.koordinatensystem') }}
                <select
                  data-test="ansicht-koordinaten"
                  [ngModel]="koordinatenWahl()"
                  (ngModelChange)="koordinatenWaehlen($event)"
                >
                  <option value="">{{ t('lage.standard_verwaltung') }}</option>
                  @for (k of koordinatensysteme; track k) {
                    <option [value]="k">{{ t('lage.koordinaten.' + k) }}</option>
                  }
                </select>
              </label>
              @if (erlaubteNavi().length > 1) {
                <label>
                  {{ t('lage.navigations_app') }}
                  <select
                    data-test="ansicht-navi"
                    [ngModel]="naviWahl()"
                    (ngModelChange)="naviWaehlen($event)"
                  >
                    <option value="">{{ t('lage.standard_verwaltung') }}</option>
                    @for (n of erlaubteNavi(); track n) {
                      <option [value]="n">{{ t('lage.navi.' + n) }}</option>
                    }
                  </select>
                </label>
              }
              <h3>{{ t('lage.fokus.titel') }}</h3>
              <div class="zeile" data-test="fokus">
                @if (gebiet()) {
                  <button (click)="fokus('gebiet')">{{ t('lage.fokus.gebiet') }}</button>
                }
                @if (lage.value()?.einsatzkraefte?.length) {
                  <button (click)="fokus('kraefte')">{{ t('lage.fokus.kraefte') }}</button>
                }
                <button
                  data-test="fokus-auto"
                  [attr.aria-pressed]="autoUebersicht()"
                  (click)="fokus('auto')"
                >
                  {{ t('lage.fokus.auto') }}
                </button>
              </div>
            }
            @case ('gebiet') {
              @for (z of gebietZeilen(); track $index) {
                <p>{{ z }}</p>
              }
              @if (absucheStand(); as a) {
                <p data-test="absuche-stand">
                  {{ t('lage.absuche_stand', { p: a.prozent, m: (a.luecke | number: '1.0-0') }) }}
                </p>
              }
              @if (gebiet(); as g) {
                <div class="zeile">
                  <button (click)="gebietZeigen()">{{ t('lage.gebiet_zeigen') }}</button>
                  @if (g.teile.length > 1) {
                    @for (tg of g.teile; track tg.schluessel; let i = $index) {
                      <button data-test="fokus-teil" (click)="fokus('gebiet', i)">
                        {{ t('lage.fokus.teil', { n: i + 1 }) }}
                      </button>
                    }
                  }
                </div>
              }
            }
            @case ('pls') {
              @if (lage.value(); as l) {
                <label>
                  {{ t('lage.pls_fuer') }}
                  <select [(ngModel)]="plsFuer">
                    @if (leitung()) {
                      <option [ngValue]="null">{{ t('lage.pls_einsatz') }}</option>
                    }
                    @if (an('res')) {
                      @for (r of l.rettlinge; track r.id) {
                        <option [ngValue]="r.id">{{ name(r) }}</option>
                      }
                    }
                  </select>
                </label>
                <label>
                  {{ t('lage.pls_zeit') }}
                  <input type="datetime-local" [(ngModel)]="plsZeit" />
                </label>
                <p class="hinweis">{{ t('lage.pls_zeit_hinweis') }}</p>
                <div class="zeile">
                  <button class="primaer" data-test="pls-setzen" (click)="plsStarten()">
                    {{ t('lage.auf_karte') }}
                  </button>
                  @if (plsVorhanden()) {
                    <button [disabled]="aktion.laeuft()" (click)="plsEntfernen()">
                      {{ t('lage.pls_entfernen') }}
                    </button>
                  }
                </div>
              }
            }
            @case ('fliess') {
              @if (an('hydro') && an('flow')) {
                @if (kennlinie(); as k) {
                  <sw-kennlinie [kennlinie]="k" [einheit]="einheiten.einheit()" />
                  <button data-test="kennlinie-zurueck" (click)="kennlinie.set(null)">
                    {{ t('allgemein.zurueck') }}
                  </button>
                } @else {
                  <sw-fliess
                    [daten]="fliessVorhersage.value() ?? null"
                    [einheit]="einheiten.einheit()"
                    [bearbeiten]="teilnehmend()"
                    (uebernehmen)="vorschlagUebernehmen($event)"
                    (kennlinie)="kennlinieZeigen($event)"
                  />
                }
                <h3>{{ t('fliess.manuell') }}</h3>
              }
              <label>
                {{ t(einheiten.eingabeKmh() ? 'lage.fliess_kmh' : 'lage.fliess_ms') }}
                <input
                  type="number"
                  min="0"
                  [max]="einheiten.eingabeKmh() ? 54 : 15"
                  step="0.1"
                  data-test="fliess-kmh"
                  [(ngModel)]="fliessKmh"
                />
              </label>
              @if (bild.value()?.fliessQuelle; as q) {
                <p class="hinweis">{{ t('lage.fliess_quelle', { quelle: q }) }}</p>
              }
              <button
                class="primaer"
                data-test="fliess-speichern"
                [disabled]="aktion.laeuft() || fliessKmh === null"
                (click)="fliessSpeichern()"
              >
                {{ t('allgemein.speichern') }}
              </button>
            }
            @case ('markierung') {
              <label>
                {{ t('lage.form') }}
                <select [(ngModel)]="form">
                  <option value="Punkt">{{ t('lage.formen.Punkt') }}</option>
                  <option value="Linie">{{ t('lage.formen.Linie') }}</option>
                  <option value="Bereich">{{ t('lage.formen.Bereich') }}</option>
                </select>
              </label>
              <label>
                {{ t('einsatz.name') }}
                <input data-test="markierung-name" [(ngModel)]="markierungName" maxlength="80" />
              </label>
              @if (form === 'Punkt') {
                <label>
                  {{ t('lage.symbol') }}
                  <select [(ngModel)]="markierungSymbol">
                    <option [ngValue]="null">{{ t('lage.ohne_symbol') }}</option>
                    @for (s of bild.value()?.einstellungen?.symbole ?? []; track s.schluessel) {
                      <option [ngValue]="s.schluessel">{{ s.kategorie }}: {{ s.name }}</option>
                    }
                  </select>
                </label>
              }
              <label>
                {{ t('lage.farbe') }}
                <input type="color" [(ngModel)]="markierungFarbe" />
              </label>
              <button
                class="primaer"
                data-test="markierung-setzen"
                [disabled]="!markierungName.trim() && !markierungSymbol"
                (click)="markierungStarten()"
              >
                {{ t('lage.auf_karte') }}
              </button>
            }
            @case ('distanz') {
              @if (distanzErgebnis(); as d) {
                <p>{{ t('lage.luftlinie', { m: (d.luft | number: '1.0-0') }) }}</p>
                @if (d.fluss !== null) {
                  <p data-test="flussdistanz">
                    {{
                      t(d.abwaerts ? 'lage.entlang_ab' : 'lage.entlang_auf', {
                        km: (d.fluss / 1000 | number: '1.2-2'),
                      })
                    }}
                  </p>
                  @for (w of d.warnungen ?? []; track $index) {
                    <p data-test="distanz-warnung">
                      ⚠️ <span translate="no">{{ w.name }}</span> ({{
                        t(w.sperre ? 'lage.wirkung_sperre' : 'lage.wirkung_warnung')
                      }})
                    </p>
                  }
                  <ul class="liste">
                    @for (z of d.zeiten; track z.kmh) {
                      <li>
                        {{
                          t(z.aktuell ? 'lage.zeit_aktuell' : 'lage.zeit_bei', {
                            tempo: tempo(z.kmh / 3.6),
                            dauer: dauer(z.s),
                          })
                        }}
                      </li>
                    }
                  </ul>
                } @else {
                  <p>{{ t(d.fehler ?? 'lage.kein_weg') }}</p>
                }
              } @else {
                <p>{{ t('allgemein.laedt') }}</p>
              }
              <button (click)="distanzStarten()">{{ t('lage.neu_messen') }}</button>
            }
            @case ('wasserzeit') {
              <sw-wasserzeit
                [leitung]="leitung()"
                [teilnehmend]="teilnehmend()"
                [ich]="ich()"
                [kraefte]="lage.value()?.einsatzkraefte ?? []"
              />
            }
            @case ('markierungen') {
              <sw-markierungen-fenster
                [pls]="plsEintraege()"
                [markierungen]="bild.value()?.markierungen ?? []"
                [standorte]="standortAbschnitte()"
                [aus]="markierungenAus()"
                [ohneKategorie]="t('markierungen.ohne_kategorie')"
                (umschalten)="markierungenUmschalten($event)"
                (zeigen)="punkteZeigen($event)"
              />
            }
            @case ('funk') {
              <sw-funk [einsatzId]="id()" [gemeinsam]="!!lage.value()?.gemeinsam" />
            }
            @case ('fotos') {
              <sw-fotos
                [einsatzId]="id()"
                [daten]="fotos.value() ?? null"
                [senden]="teilnehmend() || leitung()"
                [gewaehlt]="fotoGewaehlt()"
                (geaendert)="fotos.reload()"
                (zeigen)="fotoZeigen($event)"
              />
            }
            @case ('dokumente') {
              <sw-externe-dokumente [einsatzId]="id()" />
            }
            @case ('checklisten') {
              <sw-checklisten-fenster [einsatzId]="id()" />
            }
            @case ('uebung') {
              @if (uebung.value(); as u) {
                <sw-uebung-fenster [einsatzId]="id()" [stand]="u" (geaendert)="uebungNeu()" />
              }
            }
            @case ('konzepte') {
              @if (konzepte.value(); as k) {
                <sw-konzepte-fenster
                  [einsatzId]="id()"
                  [stand]="k"
                  (geaendert)="konzepteNeu($event)"
                  (vorschau)="konzeptVorschau.set($event)"
                />
              }
            }
            @case ('lagebild') {
              <sw-lagebild-fenster
                [einsatzId]="id()"
                [suchgebiet]="suchgebietLinien()"
                [ansicht]="ansicht"
              />
            }
            @case ('assistent') {
              <sw-assistent funktion="sit" [einsatzId]="id()" [immerOffen]="true" />
            }
            @case ('oeffentlich') {
              <sw-oeffentlich-schalter [mandant]="kontext.kennung()" [einsatzId]="id()" />
            }
            @case ('unwetter') {
              <sw-unwetter [daten]="unwetterEinsatz.value() ?? null" />
            }
            @case ('pegel') {
              <sw-pegel
                [daten]="pegel.value() ?? null"
                (waehlen)="stationZeigen($event)"
                (ortZeigen)="ortZeigen($event)"
              />
            }
            @case ('partner') {
              @for (o of partner.value() ?? []; track o.organisation) {
                <section data-test="partner-liste">
                  <h3 translate="no">{{ o.organisation }}</h3>
                  @if (o.fehler) {
                    <p class="hinweis">{{ t('fehler.' + o.fehler) }}</p>
                  } @else {
                    @for (k of o.einsatzkraefte; track k.id) {
                      <p class="zeile">
                        <span translate="no">{{ k.name }}</span>
                        @if (k.rolle) {
                          <small translate="no">{{ k.rolle }}</small>
                        }
                        @if (
                          k.breite !== null &&
                          k.breite !== undefined &&
                          k.laenge !== null &&
                          k.laenge !== undefined
                        ) {
                          <button (click)="partnerZeigen(k)">{{ t('foederation.zeigen') }}</button>
                        }
                      </p>
                    }
                    @for (x of o.externe; track x.id) {
                      <p class="zeile">
                        <span translate="no">{{ x.name }}</span>
                        <small>{{ t('foederation.extern') }}</small>
                        @if (
                          x.breite !== null &&
                          x.breite !== undefined &&
                          x.laenge !== null &&
                          x.laenge !== undefined
                        ) {
                          <button (click)="partnerZeigen(x)">{{ t('foederation.zeigen') }}</button>
                        }
                      </p>
                    }
                    @if (!o.einsatzkraefte.length && !o.externe.length) {
                      <p class="hinweis">{{ t('foederation.keine_kraefte') }}</p>
                    }
                  }
                </section>
              } @empty {
                <p class="hinweis">{{ t('foederation.keine_partnerlage') }}</p>
              }
            }
            @case ('auswahl') {
              @if (auswahl(); as a) {
                @switch (a.art) {
                  @case ('markierung') {
                    <h3 translate="no">{{ a.m.name }}</h3>
                    <p>{{ t('lage.formen.' + a.m.form) }} · {{ a.m.erstellt | date: 'short' }}</p>
                    @if (konzeptName(a.m.konzeptId); as kn) {
                      <p data-test="aus-konzept">
                        {{ t('konzepte.aus_konzept') }} <span translate="no">{{ kn }}</span>
                      </p>
                    }
                    @if (besetzt(a.m); as b) {
                      <p data-test="besetzung">
                        @if (b.length) {
                          {{ t('konzepte.besetzt_durch') }}
                          <span translate="no">{{ b.join(', ') }}</span>
                        } @else {
                          {{ t('konzepte.nicht_besetzt') }}
                        }
                      </p>
                    }
                    @if (eta(a.m.punkte); as e) {
                      <p class="eta">⏱ {{ e }}</p>
                    }
                    @if (leitung() && an('poi')) {
                      <button
                        data-test="markierung-entfernen"
                        [disabled]="aktion.laeuft()"
                        (click)="markierungLoeschen(a.m.id)"
                      >
                        {{ t('einsatz.entfernen') }}
                      </button>
                    }
                  }
                  @case ('standort') {
                    <h3 translate="no">{{ a.f.name }}</h3>
                    @if (a.f.beschreibung) {
                      <p translate="no">{{ a.f.beschreibung }}</p>
                    }
                    @if (eigenschaften(a.f); as e) {
                      <p>{{ e }}</p>
                    }
                    @if (eta(a.f.punkte.length ? a.f.punkte : [[a.f.breite, a.f.laenge]]); as e) {
                      <p class="eta">⏱ {{ e }}</p>
                    }
                    @for (n of naviPunkte(a.f); track $index) {
                      <p class="zeile" data-test="navigationspunkt">
                        <span translate="no">{{ n.notiz || t('lage.navigationspunkt') }}</span>
                        @if (n.meter !== null) {
                          <small
                            >({{
                              n.meter < 1000 ? n.meter + ' m' : (n.meter / 1000).toFixed(1) + ' km'
                            }})</small
                          >
                        }
                        @for (app of navApps(); track app) {
                          <a
                            class="navi"
                            [href]="navLink(app, n.ziel)"
                            target="_blank"
                            rel="noopener"
                            >🧭 {{ t('lage.navi.' + app) }}</a
                          >
                        }
                      </p>
                    }
                    @if (
                      leitung() && an('area') && istSperre(a.f) && bild.value()?.flusssperren?.an
                    ) {
                      <button (click)="sperreUmschalten(a.f.id)">
                        {{ t(sperreAus(a.f.id) ? 'lage.sperre_an' : 'lage.sperre_aus') }}
                      </button>
                    }
                  }
                  @case ('objekt') {
                    <h3 translate="no">{{ a.o.name || a.o.art }}</h3>
                    <p>
                      {{ a.o.art }}
                      @if (a.o.gewaesser) {
                        · <span translate="no">{{ a.o.gewaesser }}</span>
                      }
                    </p>
                    @if (geoRecht()) {
                      <button
                        type="button"
                        [disabled]="aktion.laeuft()"
                        (click)="objektUebernehmen(a.o)"
                        data-test="objekt-uebernehmen"
                      >
                        {{ t('lage.objekt_uebernehmen') }}
                      </button>
                    }
                  }
                  @case ('person') {
                    <h3 translate="no">{{ a.name }}</h3>
                    @if (personInfo(a); as i) {
                      @for (z of i; track $index) {
                        <p translate="no">{{ z }}</p>
                      }
                    }
                    @if (personTelefon(a); as tel) {
                      <p>
                        <span translate="no">{{ tel }}</span>
                        @if (lage.value()?.anrufen && telLink(tel); as href) {
                          <a class="knopf" [href]="href" data-test="person-anrufen">{{
                            t('direktanruf.knopf')
                          }}</a>
                        }
                      </p>
                    }
                    @if (a.zeit) {
                      <p>{{ t('lage.standort_zeit', { zeit: (a.zeit | date: 'shortTime') }) }}</p>
                    }
                    @if (eta([[a.p.lat, a.p.lon]]); as e) {
                      <p class="eta">⏱ {{ e }}</p>
                    }
                    <div class="zeile">
                      <button data-test="person-zentrieren" (click)="zentrieren(a.p)">
                        {{ t('lage.zentrieren') }}
                      </button>
                      @if (a.kontoId) {
                        <button data-test="person-folgen" (click)="folgenStarten(a.kontoId)">
                          {{ t('lage.folgen') }}
                        </button>
                      }
                      @if (a.rettlingId && teilnehmend() && an('res')) {
                        <button
                          data-test="fundort-karte"
                          (click)="modusStart({ art: 'fundort', rettlingId: a.rettlingId })"
                        >
                          {{ t('lage.fundort_karte') }}
                        </button>
                      }
                    </div>
                  }
                  @case ('station') {
                    <h3 translate="no">{{ a.s.gewaesser }}, {{ a.s.name }}</h3>
                    <p>{{ stationText(a.s) }}</p>
                    @if (stationsgeschwindigkeit(a.s.id); as g) {
                      <p data-test="station-fliess">
                        {{
                          t('fliess.station', {
                            wert: geschwindigkeit(g.geschwindigkeit),
                            tief: geschwindigkeit(g.drift.tief),
                            hoch: geschwindigkeit(g.drift.hoch),
                          })
                        }}
                        @if (g.in12h; as d) {
                          <br />
                          <small>
                            {{
                              t('fliess.station_12h', {
                                tief: geschwindigkeit(d.tief),
                                hoch: geschwindigkeit(d.hoch),
                              })
                            }}
                          </small>
                        }
                      </p>
                    }
                    @if (a.s.messzeit) {
                      <p class="hinweis">
                        {{ t('umwelt.messzeit', { zeit: (a.s.messzeit | date: 'short') }) }}
                      </p>
                    }
                  }
                  @case ('unwetter') {
                    <sw-unwetterwarnung [warnung]="a.w" />
                  }
                  @case ('heli') {
                    <h3 translate="no">
                      {{ a.h.rettung || a.h.rufzeichen || a.h.kennzeichen || a.h.hex }}
                    </h3>
                    <p translate="no">{{ a.h.rufzeichen }} {{ a.h.kennzeichen }} {{ a.h.typ }}</p>
                    <p>
                      @if (a.h.amBoden) {
                        {{ t('heli.am_boden') }}
                      } @else if (a.h.hoeheM !== null && a.h.hoeheM !== undefined) {
                        {{ t('heli.hoehe', { m: (a.h.hoeheM | number: '1.0-0') }) }}
                      }
                      @if (a.h.geschwindigkeitMs !== null && a.h.geschwindigkeitMs !== undefined) {
                        ·
                        {{ t('heli.tempo', { tempo: tempo(+a.h.geschwindigkeitMs, 0) }) }}
                      }
                    </p>
                    <p class="hinweis">
                      {{ t('heli.gesehen', { zeit: (a.h.gesehen | date: 'mediumTime') }) }}
                    </p>
                  }
                  @case ('fahrzeug') {
                    <h3 translate="no">{{ a.f.name }}</h3>
                    <p>
                      <span translate="no">{{ a.f.art }}</span>
                      @if (a.f.gesehen) {
                        · {{ t('fahrzeug.gesehen', { zeit: (a.f.gesehen | date: 'shortTime') }) }}
                      }
                    </p>
                    @if (a.f.batterieProzent !== null && +a.f.batterieProzent < 20) {
                      <p class="warnung">
                        {{ t('fahrzeug.batterie', { n: a.f.batterieProzent }) }}
                      </p>
                    }
                    @if (a.f.nichtEinsatzbereit) {
                      <p class="warnung" data-test="fz-nicht-bereit">
                        {{ t('fahrzeug.nicht_einsatzbereit') }}:
                        <span translate="no">{{ a.f.nichtEinsatzbereit }}</span>
                      </p>
                    }
                    @if (a.f.maengel.length) {
                      <p>{{ t('mangel.titel') }}:</p>
                      <ul translate="no">
                        @for (m of a.f.maengel; track $index) {
                          <li>{{ m }}</li>
                        }
                      </ul>
                    }
                    @if (a.f.anBord.length) {
                      <p>
                        {{ t('fahrzeug.an_bord') }}:
                        <span translate="no">{{ personenNamen(a.f.anBord) }}</span>
                      </p>
                    }
                    @if (geladen(a.f.id).length) {
                      <p>
                        {{ t('fahrzeug.geladen') }}:
                        <span translate="no">{{ geladen(a.f.id) }}</span>
                      </p>
                    }
                    @if (fahrzeuge.value()?.verbindbar) {
                      @if (a.f.traegerId) {
                        <button data-test="fz-abladen" (click)="fahrzeugVerladen(a.f, null)">
                          {{ t('fahrzeug.abladen') }}
                        </button>
                      } @else if (a.f.traeger.length) {
                        <label>
                          {{ t('fahrzeug.verladen') }}
                          <select
                            data-test="fz-verladen"
                            (change)="fahrzeugVerladen(a.f, $any($event.target).value)"
                          >
                            <option value=""></option>
                            @for (id of a.f.traeger; track id) {
                              <option [value]="id" translate="no">{{ fahrzeugName(id) }}</option>
                            }
                          </select>
                        </label>
                      }
                    }
                    @if (a.f.breite !== null && a.f.laenge !== null) {
                      <button (click)="zentrieren({ lat: +a.f.breite, lon: +a.f.laenge })">
                        {{ t('lage.zentrieren') }}
                      </button>
                    }
                  }
                  @case ('strecke') {
                    <h3>{{ t(a.abgesucht ? 'lage.strecke_abgesucht' : 'lage.strecke_offen') }}</h3>
                    <p>{{ t('lage.strecke_laenge', { m: (a.laenge | number: '1.0-0') }) }}</p>
                    @if (a.zeit) {
                      <p>
                        {{
                          t('lage.strecke_zuletzt', {
                            zeit: (a.zeit * 1000 | date: 'shortTime'),
                            wer: kontoName(a.konto),
                          })
                        }}
                      </p>
                    }
                    @if (leitung()) {
                      <button
                        data-test="strecke-markieren"
                        [disabled]="aktion.laeuft()"
                        (click)="streckeMarkieren(a.keys, !a.abgesucht, a.laenge)"
                      >
                        {{
                          t(a.abgesucht ? 'lage.strecke_zuruecksetzen' : 'lage.strecke_markieren')
                        }}
                      </button>
                    }
                  }
                }
                @if (punktVon(a); as p) {
                  @if (koordinaten(p); as k) {
                    <p class="hinweis" data-test="koordinaten">{{ k }}</p>
                  }
                  <div class="zeile" data-test="navigation">
                    @for (app of navApps(); track app) {
                      <a class="navi" [href]="navLink(app, p)" target="_blank" rel="noopener"
                        >🧭 {{ t('lage.navi.' + app) }}</a
                      >
                    }
                  </div>
                }
              }
            }
          }
        </aside>
      }
      <sw-sicherheitsleiste [teilnehmend]="teilnehmend()" />
      <aside
        class="fenster breit"
        role="dialog"
        [hidden]="fenster() !== 'einsatz'"
        [attr.aria-label]="t('lage.einsatz')"
      >
        <header>
          <b>{{ t('lage.einsatz') }}</b>
          <button [attr.aria-label]="t('allgemein.schliessen')" (click)="fenster.set(null)">
            ✕
          </button>
        </header>
        <sw-einsatz [id]="id()" />
      </aside>
      @for (teil of einsatzTeile; track teil.fenster) {
        @if (fenster() === teil.fenster) {
          <aside class="fenster" role="dialog" [attr.aria-label]="t(teil.titel)">
            <header>
              <b>{{ t(teil.titel) }}</b>
              <button [attr.aria-label]="t('allgemein.schliessen')" (click)="fenster.set(null)">
                ✕
              </button>
            </header>
            <sw-einsatz
              [id]="id()"
              [teil]="teil.fenster"
              [wasserzeiten]="wasserzeitJe()"
              [aufKarte]="true"
              [navigation]="rettlingNavi()"
              (fundort)="modusStart({ art: 'fundort', rettlingId: $event })"
              (suchgebiet)="plsFuerRettling($event)"
              (zeigen)="rettlingZeigen($event)"
            />
          </aside>
        }
      }
      @if (lage.error()) {
        <div class="meldung-oben">
          <sw-meldung>{{ t(fehler(lage.error())) }}</sw-meldung>
        </div>
      }
    </ng-container>
  `,
  styles: `
    :host {
      position: fixed;
      inset: 0;
      z-index: 10;
      overflow: hidden;
      overscroll-behavior: none;
      touch-action: none;
    }
    .karte {
      position: absolute;
      inset: 0;
      background: #dfe6ee;
    }
    .knoepfe {
      position: absolute;
      top: max(0.6rem, env(safe-area-inset-top));
      left: 0.6rem;
      z-index: 1000;
      display: flex;
      gap: 0.4rem;
    }
    .kartenknoepfe {
      position: absolute;
      right: 0.6rem;
      bottom: calc(7rem + env(safe-area-inset-bottom));
      z-index: 1000;
      display: flex;
      flex-direction: column;
      align-items: flex-end;
      gap: 0.4rem;
    }
    .kartenknoepfe .fab {
      position: relative;
    }
    .fab.klein {
      min-height: 2rem;
    }
    .zahl {
      position: absolute;
      top: -0.4rem;
      right: -0.4rem;
      min-width: 1.2rem;
      padding: 0 0.25rem;
      border-radius: 0.6rem;
      font-size: 0.75rem;
      line-height: 1.2rem;
      background: var(--hov, #ddd);
      color: inherit;
    }
    .zahl.rot {
      background: var(--alarm, #c62828);
      color: #fff;
    }
    .fab {
      min-width: 2.75rem;
      min-height: 2.75rem;
      border-radius: 0.6rem;
      border: 1px solid var(--line, #999);
      background: var(--bg, #fff);
      color: inherit;
      font-size: 1.1rem;
      box-shadow: 0 1px 4px #0004;
    }
    .leiste,
    .meldung-oben {
      position: absolute;
      top: calc(max(0.6rem, env(safe-area-inset-top)) + 3.4rem);
      left: 50%;
      transform: translateX(-50%);
      z-index: 1001;
      max-width: calc(100% - 1.2rem);
    }
    .leiste {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
      align-items: center;
      padding: 0.4rem 0.6rem;
      border-radius: 0.6rem;
      background: var(--bg, #fff);
      box-shadow: 0 1px 6px #0005;
    }
    .aufzeichnung-hinweis {
      position: absolute;
      top: max(0.6rem, env(safe-area-inset-top));
      left: 50%;
      transform: translateX(-50%);
      z-index: 1000;
      padding: 0.15rem 0.6rem;
      border-radius: 1rem;
      background: var(--alarm);
      color: #fff;
      font-size: 0.85rem;
      pointer-events: none;
    }
    .hinweis-oben,
    .folgen-chip {
      position: absolute;
      top: max(0.6rem, env(safe-area-inset-top));
      left: 50%;
      transform: translateX(-50%);
      z-index: 1000;
      max-width: min(28rem, calc(100% - 7rem));
      padding: 0.4rem 0.7rem;
      border-radius: 1rem;
      border: 1px solid #c62828;
      background: var(--bg, #fff);
      color: inherit;
    }
    .folgen-chip {
      top: max(3rem, calc(env(safe-area-inset-top) + 2.4rem));
      border-color: #1a73e8;
      display: flex;
      gap: 0.4rem;
      align-items: center;
    }
    .mein-standort {
      display: flex;
      flex-direction: column;
      gap: 0.1rem;
      padding: 0.4rem 0;
      border-top: 1px solid var(--rand, #ddd);
    }
    .gebiet-hinweis {
      position: absolute;
      bottom: max(1.6rem, env(safe-area-inset-bottom));
      left: 0.6rem;
      z-index: 1000;
      max-width: min(32rem, calc(100% - 1.2rem));
      text-align: left;
      padding: 0.4rem 0.6rem;
      border-radius: 0.5rem;
      border: 1px solid ${GEBIET};
      background: var(--bg, #fff);
      color: inherit;
    }
    .fenster {
      position: absolute;
      top: 0;
      right: 0;
      bottom: 0;
      z-index: 1002;
      width: min(24rem, 100%);
      overflow-y: auto;
      padding: 0.6rem 0.8rem calc(0.8rem + env(safe-area-inset-bottom));
      background: var(--bg, #fff);
      box-shadow: -2px 0 10px #0004;
      display: flex;
      flex-direction: column;
      gap: 0.6rem;
      touch-action: pan-y;
    }
    .fenster.breit {
      width: min(40rem, 100%);
    }
    .fenster[hidden] {
      display: none;
    }
    .fenster header {
      display: flex;
      justify-content: space-between;
      align-items: center;
      position: sticky;
      top: 0;
      background: inherit;
    }
    .fenster label {
      display: grid;
      gap: 0.2rem;
    }
    .fenster label.zeile {
      display: flex;
      gap: 0.5rem;
      align-items: center;
    }
    .fenster input,
    .fenster select {
      font-size: 16px;
    }
    .wz-oben {
      position: absolute;
      top: calc(env(safe-area-inset-top) + 0.6rem);
      left: 50%;
      transform: translateX(-50%);
      z-index: 650;
      padding: 0.3rem 0.8rem;
      border-radius: 999px;
      border: 0;
      background: #1f6fd1;
      color: #fff;
      font-variant-numeric: tabular-nums;
    }
    .wz-oben.stufe1 {
      background: #e0a800;
      color: #000;
    }
    .wz-oben.stufe2 {
      background: #c0392b;
    }
    .menuekopf {
      display: grid;
      grid-template-columns: auto 1fr;
      gap: 0.15rem 0.6rem;
      margin: 0 0 0.6rem;
      font-size: 0.85rem;
    }
    .menuekopf dt {
      opacity: 0.7;
    }
    .menuekopf dd {
      margin: 0;
    }
    .menue {
      display: grid;
      gap: 0.4rem;
    }
    .menue > * {
      text-align: left;
      padding: 0.55rem 0.6rem;
    }
    /* Leere Einträge (z. B. Assistent ohne Freigabe) sollen keine Lücke lassen. */
    .menue > :empty {
      display: none;
    }
    .zeile {
      display: flex;
      gap: 0.4rem;
      flex-wrap: wrap;
    }
    .hinweis {
      font-size: 0.85rem;
      opacity: 0.8;
    }
    .zeile.gruppe {
      justify-content: space-between;
      align-items: center;
      flex-wrap: nowrap;
    }
    .aufklappen {
      min-width: 2.75rem;
      min-height: 2.75rem;
    }
    .unterliste {
      padding-left: 1.5rem;
      display: grid;
      gap: 0.3rem;
    }
    .unwetter-hinweis {
      border-left: 4px solid #e3001b;
    }
    .pegel-hinweis {
      border-left: 4px solid #0284c7;
    }
    .liste {
      padding-left: 1.1rem;
    }
    .eta {
      font-weight: 600;
    }
    h3 {
      margin: 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Lagekarte {
  private readonly api = inject(Api);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly geoRecht = this.kontext.darf('geo');
  private readonly transloco = inject(TranslocoService);
  private readonly netze = inject(Gewaessernetze);
  private readonly sicherheit = inject(Sicherheitsstand);
  private readonly sitzung = inject(SitzungService);
  private readonly demo = inject(DemoModus);
  private readonly echtzeit = inject(EchtzeitService);
  protected readonly ich = computed(() => this.demo.ichId() ?? this.sitzung.ich()?.id ?? null);
  protected readonly stationText = (s: MessstationDto) => stationText(s, (k, p) => this.text(k, p));
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly telLink = telLink;
  protected readonly ebenen = EBENEN;

  /** Kennung des Einsatzes aus der Adresse. */
  readonly id = input.required<string>();

  private readonly element = viewChild.required<ElementRef<HTMLElement>>('karte');
  private readonly karte = signal<L.Map | null>(null);
  protected readonly zoom = signal(0);
  protected readonly fenster = signal<Fenster | null>(null);
  protected readonly modus = signal<Modus | null>(null);
  protected readonly auswahl = signal<Auswahl | null>(null);
  protected readonly jetzt = signal(Math.floor(Date.now() / 1000));
  protected readonly sichtbar = signal(
    new Set<Ebene>(
      gemerkt(
        'sw_ebenen',
        'gebiet,absuche,markierungen,standorte,personen,pegel,helikopter,fahrzeuge,fotos,partner,unwetter',
      ).split(',') as Ebene[],
    ),
  );
  protected readonly karteGewaehlt = signal(gemerkt('sw_grundkarte', ''));
  protected readonly distanzErgebnis = signal<{
    luft: number;
    fluss: number | null;
    abwaerts: boolean;
    fehler?: string;
    zeiten: { kmh: number; s: number; aktuell: boolean }[];
    /** Feste Standorte mit Warnung oder Sperre am Weg (WZ-04). */
    warnungen?: { name: string; sperre: boolean }[];
  } | null>(null);

  protected plsFuer: string | null = null;
  protected plsZeit = '';
  protected fliessKmh: number | null = null;
  protected form: Lageform = 'Punkt';
  protected markierungName = '';
  protected markierungSymbol: string | null = null;
  protected markierungFarbe = '#ff4d2e';

  private readonly params = () => {
    const mandant = this.kontext.kennung();
    return mandant ? { mandant, id: this.id() } : undefined;
  };
  protected readonly farbschemaDienst = inject(FarbschemaService);
  protected readonly lage = resource({
    params: this.params,
    loader: ({ params }) => this.api.invoke(lageAbfragen, params),
  });
  protected readonly bild = resource({
    params: this.params,
    loader: ({ params }) => this.api.invoke(lagebildAbfragen, params),
  });
  private readonly fest = resource({
    params: () =>
      this.lage.value()?.funktionen.includes('place')
        ? this.kontext.kennung() || undefined
        : undefined,
    loader: ({ params: mandant }) => this.api.invoke(festeStandorteAbfragen, { mandant }),
  });
  /** Gemeldete Standorte und von Hand gesetzte Abschnitte, neu geladen, wenn der Stand wechselt (AS-04). */
  private readonly absuche = resource({
    params: () => {
      const p = this.params();
      const stand = this.bild.value()?.absuche?.stand;
      return p && stand !== undefined && this.an('swept') && this.an('area')
        ? { ...p, stand }
        : undefined;
    },
    loader: async ({ params }) => {
      const r = await this.api.invoke(absucheAbfragen, { mandant: params.mandant, id: params.id });
      const daten: Absuchedaten = {
        punkte: r.punkte.map((p) => ({
          lat: Number(p.breite),
          lon: Number(p.laenge),
          zeit: sek(p.zeit),
          konto: p.kontoId,
        })),
        abschnitte: new Map(
          r.abschnitte.map((a) => [
            a.schluessel,
            { zeit: sek(a.zeit), abgesucht: a.abgesucht, konto: a.kontoId },
          ]),
        ),
      };
      return daten;
    },
  });

  /** Nächste Messstationen und Werte zu Beginn und Ende (PA-01 bis PA-07). */
  protected readonly pegel = resource({
    params: () => (this.an('hydro') ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(einsatzMessstationenAbfragen, params),
  });
  /** Fliessgeschwindigkeit nach Kennlinie und Abflussvorhersage (PA-09, PA-10, PA-12); prüft auch die Meldungen. */
  protected readonly fliessVorhersage = resource({
    params: () => (this.an('hydro') && this.an('flow') ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(fliessvorhersageAbfragen, params),
  });
  /** Geschwindigkeit an den Stationen mit Kennlinie (Anzeige beim Antippen). */
  protected readonly stationsgeschwindigkeiten = resource({
    params: () =>
      this.an('hydro') && this.an('flow') && this.params()
        ? { mandant: this.params()!.mandant }
        : undefined,
    loader: ({ params }) => this.api.invoke(fliessgeschwindigkeitenAbfragen, params),
  });
  protected readonly kennlinie = signal<KennlinieDto | null>(null);
  /** Alle Warnungen für die Kartenebene (UW-01, UW-09). */
  protected readonly unwetterKarte = resource({
    params: () => {
      const p = this.params();
      return p && this.an('meteo') ? { mandant: p.mandant, einsatz: p.id } : undefined;
    },
    loader: ({ params }) => this.api.invoke(unwetterAbfragen, params),
  });
  /** Warnungen, die den Einsatz betreffen (UW-04); der Server meldet dabei neue oder höhere (UW-05). */
  protected readonly unwetterEinsatz = resource({
    params: () => (this.an('meteo') ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(einsatzUnwetterAbfragen, params),
  });
  /** Pro Gerät ausgeblendete Gefahrentypen, nur für die Kartenebene (UW-09). */
  protected readonly unwetterAus = signal(
    new Set(gemerkt('sw_unwetter_aus', '').split(',').filter(Boolean)),
  );
  /** Aufgeklappte Gruppen im Fenster «Ansicht», pro Gerät (UW-10). */
  protected readonly offen = signal(
    new Set(gemerkt('sw_ansicht_offen', '').split(',').filter(Boolean) as Gruppe[]),
  );
  /** Eingeschaltete Gefahrentypen mit der Zahl aktueller Warnungen, auch ohne Warnung (UW-09). */
  protected readonly unwetterTypen = computed(() => {
    const u = this.unwetterKarte.value();
    if (!u) {
      return [];
    }
    return UNWETTER_TYPEN.filter((ty) => u.typen.includes(ty)).map((typ) => ({
      typ,
      anzahl: u.warnungen.filter((w) => w.typ === typ).length,
    }));
  });
  /** Pegelwarnungen der letzten Stunde (PA-18). */
  protected readonly pegelNeu = computed(() =>
    neueWarnungen(this.pegel.value()?.ueberwachung?.warnungen, this.jetzt() * 1000),
  );
  protected readonly unwetterHoechste = computed(() =>
    Math.max(0, ...(this.unwetterEinsatz.value()?.betroffen ?? []).map((w) => Number(w.stufe))),
  );
  /** Fotos des Einsatzes mit Standort (FO-01 bis FO-05). */
  protected readonly fotos = resource({
    params: () => {
      const p = this.params();
      return p && this.an('photos') ? { mandant: p.mandant, einsatzId: p.id } : undefined;
    },
    loader: ({ params }) => this.api.invoke(fotosAbfragen, params),
  });
  protected readonly fotoGewaehlt = signal<string | null>(null);
  /** Übung aus einer Planung: Abfrage gibt fällige Elemente frei, die Elemente sieht nur die Übungsleitung (UE-03). */
  protected readonly uebung = resource({
    params: () => {
      const p = this.params();
      return p ? { mandant: p.mandant, einsatzId: p.id } : undefined;
    },
    loader: ({ params }) => this.api.invoke(uebungsstandAbfragen, params),
  });
  /** Einsatzkonzepte (KZ-04 bis KZ-09); die Abfrage lädt automatische Konzepte und schlägt passende vor. */
  protected readonly konzepte = resource({
    params: () => {
      const p = this.params();
      return p && this.an('cc') ? { mandant: p.mandant, einsatzId: p.id } : undefined;
    },
    loader: ({ params }) => this.api.invoke(einsatzkonzepteAbfragen, params),
  });
  /** Konzept, dessen Geltungsbereich und Elemente die Karte gestrichelt zeigt (KZ-05). */
  protected readonly konzeptVorschau = signal<string | null>(null);
  /** Offene Vorschläge für die Einsatzleitung (Hinweis auf der Karte). */
  protected readonly vorschlaege = computed(() =>
    this.konzepte.value()?.leitung && this.leitung()
      ? this.konzepte.value()!.konzepte.filter((k) => k.zustand === 'vorschlag')
      : [],
  );
  private readonly anschlussGemeldet = new Set<string>();
  /** Lage der Partnerorganisationen im gemeinsamen Einsatz, nur lesend (PO-06, PO-07). */
  protected readonly partner = resource({
    params: () => (this.lage.value()?.gemeinsam ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(partnerlageAbfragen, params),
  });
  protected readonly partnerAus = signal(new Set<string>());
  /** Helikopter in der Relevanzzone (HE-01 bis HE-04). */
  protected readonly heli = resource({
    params: () =>
      this.lage.value() && !this.lage.value()!.einsatz.beendet ? this.params() : undefined,
    loader: ({ params }) => this.api.invoke(helikopterAbfragen, params),
  });

  /** Fahrzeuge mit Beacon im Einsatz (FZ-01 bis FZ-15). */
  protected readonly fahrzeuge = resource({
    params: () => (this.lage.value() && this.an('veh') ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(fahrzeugeImEinsatz, params),
  });

  protected readonly leitung = computed(
    () => !!this.lage.value()?.ich.leitung && !this.lage.value()?.einsatz.beendet,
  );
  protected readonly teilnehmend = computed(
    () => !!this.lage.value()?.ich.teilnehmend && !this.lage.value()?.einsatz.beendet,
  );
  /* ---------- Einsatzkräfte auf der Karte (EK-01 bis EK-09, EI-25, EI-35, EI-37) ---------- */
  private readonly router = inject(Router);
  protected readonly lv95Text = lv95Text;
  protected readonly koordinatensysteme = KOORDINATENSYSTEME;

  /** Koordinatensystem dieses Geräts; leer = Standard der Verwaltung (WZ-03). */
  protected readonly koordinatenWahl = signal(gemerkt('sw_koordinaten', ''));
  protected readonly koordinatensystem = computed(
    () => this.koordinatenWahl() || this.bild.value()?.einstellungen?.koordinatensystem || 'lv95',
  );
  protected koordinaten(p: LL): string {
    return koordinatenText(p, this.koordinatensystem());
  }
  protected koordinatenWaehlen(w: string): void {
    this.koordinatenWahl.set(w);
    merken('sw_koordinaten', w);
  }

  /** Navigations-App dieses Geräts; leer = Standard der Verwaltung (WZ-02). */
  protected readonly naviWahl = signal(gemerkt('sw_navi', ''));
  protected readonly erlaubteNavi = computed(
    () => this.bild.value()?.einstellungen?.navigationsApps ?? [],
  );
  protected readonly einheiten = inject(Einheiten);
  /** KO-09: Geschwindigkeit (m/s) in der Einheit aus Profil bzw. Organisation. */
  protected tempo(ms: number, stellen = 1): string {
    return geschwindigkeitText(
      ms,
      this.einheiten.einheit(),
      this.transloco.getActiveLang(),
      stellen,
    );
  }
  protected readonly navApps = computed(() => {
    const erlaubt = this.erlaubteNavi();
    const std = this.bild.value()?.einstellungen?.navigationStandard ?? '';
    const w = erlaubt.includes(this.naviWahl()) ? this.naviWahl() : std;
    return erlaubt.includes(w) ? [w] : erlaubt.slice(0, 1);
  });
  /** MB-15: Navigationspunkte nach Luftlinie vom eigenen Standort. */
  protected naviPunkte(f: FesterStandortDto) {
    return f.navigation.length ? naviZiele(f, this.eigenePos()) : [];
  }
  protected navLink(app: string, p: LL): string {
    return navigationsLink(app, p);
  }
  protected naviWaehlen(w: string): void {
    this.naviWahl.set(w);
    merken('sw_navi', w);
  }

  /** Richtungskegel am eigenen Standort (KA-17), pro Gerät ausschaltbar, Standard an. */
  protected readonly kegel = signal(gemerkt('sw_kegel', '1') !== '0');
  /** Richtung aus dem Kompass bzw. aus der GPS-Bewegung, in Grad ab Norden. */
  private readonly kompass = signal<number | null>(null);
  private readonly gpsRichtung = signal<number | null>(null);
  protected readonly richtung = computed(() => this.kompass() ?? this.gpsRichtung());
  protected kegelSetzen(an: boolean): void {
    this.kegel.set(an);
    merken('sw_kegel', an ? '1' : '0');
  }

  /** Namen fester Standorte auf der Karte (MB-10), pro Gerät, Standard an. */
  protected readonly standortNamen = signal(gemerkt('sw_standortnamen', '1') !== '0');
  protected standortNamenSetzen(an: boolean): void {
    this.standortNamen.set(an);
    merken('sw_standortnamen', an ? '1' : '0');
  }

  /** Auto-Übersicht (KA-06): hält alle aktiven Positionen im Bild, bis die Karte von Hand verschoben wird. */
  protected readonly autoUebersicht = signal(false);

  /** Punkt einer Auswahl für Koordinaten und Navigation. */
  protected punktVon(a: Auswahl): LL | null {
    const ll = (b: number | string, l: number | string) => ({ lat: Number(b), lon: Number(l) });
    switch (a.art) {
      case 'person':
        return a.p;
      case 'standort':
        return ll(a.f.breite, a.f.laenge);
      case 'objekt':
        return ll(a.o.breite, a.o.laenge);
      case 'station':
        return ll(a.s.breite, a.s.laenge);
      case 'markierung':
        return a.m.punkte.length ? ll(a.m.punkte[0][0], a.m.punkte[0][1]) : null;
      default:
        return null;
    }
  }
  protected readonly gms = gms;
  /** Eigener Standort des Geräts, nur zur Anzeige (das Teilen regelt die Einsatzansicht). */
  protected readonly eigenePos = signal<(LL & { acc: number }) | null>(null);
  /** Konto, dem die Karte folgt (EK-03). */
  protected readonly folgen = signal<string | null>(null);
  protected readonly nichtAngenommen = computed(() => {
    const l = this.lage.value();
    return !!l && !l.einsatz.beendet && !l.ich.teilnehmend;
  });
  private readonly einsaetze = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(einsaetzeAbfragen, { mandant }),
  });
  protected readonly laufende = computed(() =>
    (this.einsaetze.value() ?? []).filter((e) => !e.beendet),
  );
  protected readonly andereEinsaetze = computed(() =>
    this.laufende().filter((e) => e.id !== this.id()),
  );
  /** Lage der übrigen laufenden Einsätze (EI-37): PLS und Rettlinge, abgeschwächt. */
  private readonly andereBilder = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      const ids = this.andereEinsaetze().map((e) => e.id);
      return mandant && ids.length ? { mandant, ids } : undefined;
    },
    loader: ({ params }) =>
      Promise.all(
        params.ids.map((id) =>
          this.api.invoke(lagebildAbfragen, { mandant: params.mandant, id }).catch(() => null),
        ),
      ),
  });

  protected einsatzWechseln(id: string): void {
    if (id && id !== this.id()) {
      einsatzMerken(this.kontext.kennung(), id);
      this.fenster.set(null);
      const pfad = this.router.url.split(/[?#]/)[0].replace(/[^/]+$/, encodeURIComponent(id));
      void this.router.navigateByUrl(pfad);
    }
  }

  /** Seitenfenster aus der Einsatzansicht (EK-02, RE-03, NA-04). */
  protected readonly einsatzTeile = [
    { fenster: 'kraefte', titel: 'lage.kraefte' },
    { fenster: 'rettlinge', titel: 'einsatz.rettlinge' },
    { fenster: 'nachrichten', titel: 'lage.nachrichten' },
  ] as const;
  /** Kartenknöpfe eingeklappt, je Gerät gemerkt (KA-07). */
  protected readonly knoepfeZu = signal(gemerkt('sw_knoepfe_zu', '') === '1');
  /** Rote Zähler: nicht gerettete Rettlinge und ungelesene Nachrichten anderer. */
  protected readonly zaehler = computed(() => {
    const l = this.lage.value();
    if (!l) return { vermisst: 0, ungelesen: 0 };
    const bis = l.ich.gelesenBis ? Date.parse(l.ich.gelesenBis) : 0;
    return {
      vermisst: this.an('res') ? l.rettlinge.filter((r) => r.stand !== 'Gerettet').length : 0,
      ungelesen:
        this.an('msg') && l.ich.nachrichtenLesen
          ? l.nachrichten.filter((n) => Date.parse(n.zeit) > bis && n.kontoId !== l.ich.kontoId)
              .length
          : 0,
    };
  });
  protected knoepfeUmschalten(): void {
    const zu = !this.knoepfeZu();
    this.knoepfeZu.set(zu);
    try {
      localStorage.setItem('sw_knoepfe_zu', zu ? '1' : '');
    } catch {
      // nur für diese Sitzung
    }
  }
  /** Navigation zum Fundort eines Rettlings (RE-04). */
  protected readonly rettlingNavi = computed(() => {
    const app = this.navApps()[0];
    return app
      ? (r: RettlingDto) => navigationsLink(app, { lat: Number(r.breite), lon: Number(r.laenge) })
      : null;
  });
  protected plsFuerRettling(id: string): void {
    this.plsFuer = id;
    this.fenster.set('pls');
  }
  protected rettlingZeigen(id: string): void {
    const r = this.lage.value()?.rettlinge.find((x) => x.id === id);
    if (r?.breite == null || r.laenge == null) return;
    this.zentrieren({ lat: Number(r.breite), lon: Number(r.laenge) });
    if (innerWidth < 700) this.fenster.set(null);
  }

  protected zentrieren(p: LL): void {
    this.karte()?.setView([p.lat, p.lon], Math.max(this.karte()!.getZoom(), 16));
  }

  protected folgenStarten(kontoId: string): void {
    this.folgen.set(kontoId);
    this.fenster.set(null);
  }

  /** Telefonnummer für den Direktanruf (EK-10), wenn der Server sie liefert. */
  protected personTelefon(a: Extract<Auswahl, { art: 'person' }>): string | null {
    return a.kontoId
      ? (this.lage.value()?.einsatzkraefte.find((k) => k.kontoId === a.kontoId)?.telefon ?? null)
      : null;
  }

  /** Personeninfo (EK-09): Rolle, Einrückoption und bei Rettlingen der Stand. */
  protected personInfo(a: Extract<Auswahl, { art: 'person' }>): string[] {
    const l = this.lage.value();
    if (!l) {
      return [];
    }
    const rolle = (id: string | null | undefined) =>
      l.spezialrollen.find((r) => r.id === id)?.name ?? '';
    if (a.kontoId) {
      const k = l.einsatzkraefte.find((x) => x.kontoId === a.kontoId);
      const option = l.einrueckoptionen.find((o) => o.id === k?.einrueckoptionId)?.name ?? '';
      const status = l.status?.find((s) => s.code === k?.status)?.name ?? '';
      const wz = this.wasserzeitJe().get(a.kontoId);
      return [
        [rolle(k?.spezialrolleId), option].filter((x) => x).join(' · '),
        status,
        wz ? `${this.text('sicherheit.wasserzeit')}: ${wz.text}` : '',
      ].filter((x) => x);
    }
    if (a.externId) {
      const x = l.externe.find((e) => e.id === a.externId);
      return [rolle(x?.spezialrolleId), x?.beschreibung ?? ''].filter((z) => z);
    }
    return [];
  }

  private async standortVonHand(p: LL): Promise<void> {
    this.modusEnde();
    await this.aktion.ausfuehren('lage.standort_gesetzt', () =>
      this.api.invoke(standortMelden, {
        mandant: this.kontext.kennung(),
        body: { breite: p.lat, laenge: p.lon, genauigkeit: null, manuell: true },
      }),
    );
    this.lage.reload();
  }

  private async fundortSpeichern(rettlingId: string, p: LL): Promise<void> {
    this.modusEnde();
    await this.aktion.ausfuehren('lage.fundort_gesetzt', () =>
      this.api.invoke(fundortSetzen, {
        ...this.params()!,
        rid: rettlingId,
        body: { breite: p.lat, laenge: p.lon },
      }),
    );
    this.lage.reload();
  }

  private eigenenStandortBeobachten(): void {
    if (typeof navigator === 'undefined' || !('geolocation' in navigator)) {
      return;
    }
    const id = navigator.geolocation.watchPosition(
      (p) => {
        this.eigenePos.set({
          lat: p.coords.latitude,
          lon: p.coords.longitude,
          acc: p.coords.accuracy,
        });
        // KA-17: ohne Kompass gilt die Bewegungsrichtung, sofern das Gerät sich bewegt
        const h = p.coords.heading;
        this.gpsRichtung.set(h != null && !isNaN(h) && (p.coords.speed ?? 0) > 0.5 ? h : null);
      },
      () => this.eigenePos.set(null),
      { enableHighAccuracy: true, maximumAge: 10_000 },
    );
    inject(DestroyRef).onDestroy(() => navigator.geolocation.clearWatch(id));
  }

  /** Kompass (KA-17): läuft nur, solange der Richtungskegel angezeigt wird. */
  private kompassBeobachten(): void {
    if (typeof window === 'undefined' || !('DeviceOrientationEvent' in window)) {
      return;
    }
    const art =
      'ondeviceorientationabsolute' in window ? 'deviceorientationabsolute' : 'deviceorientation';
    const hoeren = (e: Event) => {
      const r = kompassRichtung(e as DeviceOrientationEvent, screen.orientation?.angle ?? 0);
      const alt = this.kompass();
      if (r == null || alt == null || Math.abs(((r - alt + 540) % 360) - 180) >= 2) {
        this.kompass.set(r == null ? null : Math.round(r));
      }
    };
    let aktiv = false;
    const aus = () => {
      if (aktiv) {
        window.removeEventListener(art, hoeren);
        aktiv = false;
        this.kompass.set(null);
      }
    };
    effect(() => {
      const an = this.kegel() && !!this.eigenePos();
      if (an && !aktiv) {
        window.addEventListener(art, hoeren);
        aktiv = true;
      } else if (!an) {
        aus();
      }
    });
    inject(DestroyRef).onDestroy(aus);
  }

  private andereZeichnen(): void {
    const m = this.karte();
    const bilder = this.andereBilder.value() ?? [];
    this.andereEbene ??= m ? L.layerGroup().addTo(m) : null;
    const z = this.andereEbene;
    if (!z) {
      return;
    }
    z.clearLayers();
    const name = (id: string) => this.laufende().find((e) => e.id === id)?.typname ?? '';
    for (const b of bilder) {
      if (b?.pls) {
        z.addLayer(
          L.circleMarker([Number(b.pls.breite), Number(b.pls.laenge)], {
            radius: 8,
            color: '#666',
            dashArray: '3',
            fillOpacity: 0.3,
          }).bindTooltip(
            this.transloco.translate('lage.anderer_einsatz', { name: name(b.einsatzId) }),
          ),
        );
      }
      for (const r of b?.rettlingPls ?? []) {
        z.addLayer(
          L.circleMarker([Number(r.breite), Number(r.laenge)], {
            radius: 5,
            color: '#888',
            fillOpacity: 0.3,
          }),
        );
      }
    }
  }
  private andereEbene: L.LayerGroup | null = null;

  protected readonly darfPls = computed(
    () => this.leitung() || (this.teilnehmend() && this.an('res')),
  );
  private readonly fliess = computed(() => {
    const f = this.bild.value()?.fliessgeschwindigkeit;
    return f == null ? null : Number(f);
  });

  /** WZT-05: laufende Wasserzeiten je Konto für Chips an Personen und im Fenster «Einsatzkräfte». */
  protected readonly wasserzeitJe = computed(() => {
    const st = this.sicherheit.stand.hasValue() ? this.sicherheit.stand.value() : undefined;
    return wasserzeitChips(st?.wasserzeitAn ? st.wasserzeiten : [], this.jetzt());
  });
  protected readonly eigeneWasserzeit = computed(() => {
    const ich = this.lage.value()?.ich.kontoId;
    return ich ? (this.wasserzeitJe().get(ich) ?? null) : null;
  });

  /** KA-11: Fliessgeschwindigkeit für den Menükopf. */
  protected readonly fliessText = computed(() => {
    const f = this.fliess();
    return f == null ? null : this.tempo(f);
  });

  /** Suchgebiet als Linienzüge für das Lagebild (LO-21): Linien, Ränder der Flächen und Kreise. */
  protected readonly suchgebietLinien = computed<Linienzug[]>(() =>
    (this.gebiet()?.teile ?? []).flatMap((t) => [
      ...t.linien.map((l) => l.map((p) => [p.lat, p.lon])),
      ...t.flaechen.map((f) => [...f, f[0]].filter(Boolean).map((p) => [p.lat, p.lon])),
      ...(t.kreis ? [kreisLinie(t.kreis)] : []),
    ]),
  );

  /** Aktuelle Kartenansicht [Süd, West, Nord, Ost] für das Lagebild. */
  protected readonly ansicht = (): number[] | null => {
    const b = this.karte()?.getBounds();
    return b ? [b.getSouth(), b.getWest(), b.getNorth(), b.getEast()] : null;
  };

  /** Suchgebiet aller PLS (SG); null, wenn die Funktion aus ist oder Fliessgeschwindigkeit bzw. PLS fehlen. */
  protected readonly gebiet = computed<Suchgebiet | null>(() => {
    const l = this.lage.value();
    const b = this.bild.value();
    const f = this.fliess();
    this.netze.version();
    if (!l || !b || !f || !this.an('area')) {
      return null;
    }
    const qs = quellen(l, b, this.text('lage.unbekannt'));
    if (!qs.length) {
      return null;
    }
    const ende = l.einsatz.beendet ? sek(l.einsatz.beendet) : this.jetzt();
    const weit = this.weitePunkte();
    return suchgebiet(qs, f, ende, posten(l), sperren(b, this.fest.value()), (q, drift) =>
      untracked(() => this.netze.stand(q, drift, netzWunsch(q, weit))),
    );
  });

  /** Abschnitte mit Abdeckung (AS). */
  private readonly segs = computed(() => {
    const g = this.gebiet();
    const d = this.absuche.value();
    if (!g || !d) {
      return [];
    }
    return abdeckungRechnen(
      abschnitte(g.abdeckung),
      d,
      Number(this.bild.value()?.absuche?.sichtweite ?? 0),
    );
  });
  protected readonly absucheStand = computed(() => absucheZusammenfassung(this.segs()));

  protected readonly gebietZeilen = computed(() => {
    const l = this.lage.value();
    const b = this.bild.value();
    if (!l || !b || !this.an('area')) {
      return [];
    }
    if (!this.fliess()) {
      return [this.text('lage.ohne_fliess')];
    }
    const g = this.gebiet();
    if (!g) {
      return [
        this.text(
          l.rettlinge.length && !l.rettlinge.some((r) => r.stand === 'Vermisst')
            ? 'lage.alle_gefunden'
            : 'lage.ohne_pls',
        ),
      ];
    }
    return g.teile.map((t) => {
      const wer = t.quelle.namen.length ? ` «${t.quelle.namen.join('», «')}»` : '';
      const kopf = this.text('lage.gebiet_ab', { wer });
      if (t.grund === 'zukunft') {
        return kopf + this.text('lage.gebiet_zukunft');
      }
      if (t.grund) {
        return (
          kopf +
          this.text('lage.gebiet_kreis.' + t.grund, {
            r: Math.round(t.drift),
            fehler: t.fehler ? this.text(t.fehler) : '',
          })
        );
      }
      const ende = t.ende ? ' ' + this.text('lage.ende_' + t.ende.art, { name: t.ende.name }) : '';
      return (
        kopf +
        this.text('lage.gebiet_fluss', {
          km: (t.laenge / 1000).toFixed(1),
          drift: Math.round(t.drift),
          ufer: UFER_M,
        }) +
        ende
      );
    });
  });
  protected readonly gebietText = computed(() => {
    const z = this.gebietZeilen();
    if (!z.length) {
      return '';
    }
    const a = this.absucheStand();
    const kurz = z.length > 1 ? this.text('lage.gebiet_mehrere', { n: z.length }) : z[0];
    return a ? kurz + ' · ' + this.text('lage.abgesucht_kurz', { p: a.prozent }) : kurz;
  });

  private readonly ebenenGruppen = new Map<string, L.LayerGroup>();
  private grund: L.Layer | null = null;
  private eingepasst = false;
  private distanzEbene: L.LayerGroup | null = null;
  private readonly kacheln = new Map<string, ObjektDto[] | 'laedt'>();
  private readonly kachelVersion = signal(0);

  /* ---------- Fenster «Markierungen» (MB-02, MB-18) ---------- */
  /** Im Fenster ausgeblendete Einträge (nur auf diesem Gerät, bis zum Schliessen der Karte). */
  protected readonly markierungenAus = signal<ReadonlySet<string>>(new Set());
  protected readonly plsEintraege = computed<PlsEintrag[]>(() => {
    const b = this.bild.value();
    const l = this.lage.value();
    const aus: PlsEintrag[] = [];
    if (b?.pls) {
      aus.push({
        key: 'pls:einsatz',
        name: this.text('lage.pls_einsatz'),
        punkt: { lat: Number(b.pls.breite), lon: Number(b.pls.laenge) },
      });
    }
    b?.rettlingPls.forEach((r) => {
      const rt = l?.rettlinge.find((x) => x.id === r.rettlingId);
      aus.push({
        key: 'pls:' + r.rettlingId,
        name: rt ? this.name(rt) : 'PLS',
        punkt: { lat: Number(r.breite), lon: Number(r.laenge) },
      });
    });
    return aus;
  });
  protected readonly standortAbschnitte = computed(() => {
    const f = this.fest.value();
    if (!f || !this.an('place')) {
      return [];
    }
    const g = this.gebiet();
    const nahe = Number(this.bild.value()?.einstellungen.standortNaeheKm ?? 10) * 1000;
    const ausGebiet = g?.teile.some((t) => t.linien.length || t.kreis);
    return standortAbschnitte(
      f.standorte,
      f.kategorien,
      g && ausGebiet
        ? (s: FesterStandortDto) =>
            Math.min(
              ...(s.punkte.length
                ? s.punkte.map((p) => ({ lat: Number(p[0]), lon: Number(p[1]) }))
                : [{ lat: Number(s.breite), lon: Number(s.laenge) }]
              ).map((p) => abstandSuchgebiet(g, p)),
            )
        : null,
      nahe,
      this.text('markierungen.ohne_kategorie'),
    );
  });

  protected markierungenUmschalten(keys: string[]): void {
    this.markierungenAus.update((a) => {
      const n = new Set(a);
      const einblenden = keys.every((k) => n.has(k));
      keys.forEach((k) => (einblenden ? n.delete(k) : n.add(k)));
      return n;
    });
  }

  protected punkteZeigen(p: LL[]): void {
    const m = this.karte();
    if (!m || !p.length) {
      return;
    }
    this.autoUebersicht.set(false);
    if (p.length === 1) {
      m.setView([p[0].lat, p[0].lon], Math.max(m.getZoom(), 16));
    } else {
      m.fitBounds(L.latLngBounds(p.map((q) => [q.lat, q.lon])), { padding: [40, 40], maxZoom: 17 });
    }
  }

  constructor() {
    // EI-35: Ein neuer Alarm zu einem anderen Einsatz wird gemeldet (Banner); nimmt man an keinem
    // teil, wechselt die Anzeige dorthin, ohne die Wahl zu merken.
    effect(() => {
      const m = this.echtzeit.meldung();
      if (
        m?.art === 'alarm' &&
        m.einsatzId &&
        m.einsatzId !== untracked(() => this.id()) &&
        m.mandant.toLowerCase() === this.kontext.kennung().toLowerCase() &&
        !untracked(() => this.laufende()).some((e) => e.teilnehmend)
      ) {
        const pfad = this.router.url
          .split(/[?#]/)[0]
          .replace(/[^/]+$/, encodeURIComponent(m.einsatzId));
        void this.router.navigateByUrl(pfad);
      }
    });
    // FS-08: Bildschirm wach halten, solange die Karte offen ist; FS-06: Sonnenuntergang am Einsatzort.
    bildschirmWachHalten();
    this.eigenenStandortBeobachten();
    this.kompassBeobachten();
    // EK-06: einmal melden, sobald der eigene Standort im Suchgebiet liegt (der Server loggt es nur einmal)
    let gemeldet = '';
    effect(() => {
      const e = this.eigenePos();
      const g = this.gebiet();
      const l = this.lage.value();
      if (
        !e ||
        !g ||
        !l?.ich.teilnehmend ||
        l.einsatz.beendet ||
        gemeldet === l.einsatz.id ||
        e.acc > 100
      ) {
        return;
      }
      if (imSuchgebiet(g, e)) {
        gemeldet = l.einsatz.id;
        void this.api
          .invoke(suchgebietErreicht, { mandant: this.kontext.kennung() })
          .catch(() => (gemeldet = ''));
      }
    });
    effect(() => this.andereZeichnen());
    // EK-03: der gewählten Person folgen; endet, wenn sie nicht mehr teilnimmt
    effect(() => {
      const f = this.folgen();
      const l = this.lage.value();
      if (!f || !l) {
        return;
      }
      const k = l.einsatzkraefte.find((x) => x.kontoId === f);
      if (!k) {
        this.folgen.set(null);
      } else if (k.breite != null && k.laenge != null) {
        this.karte()?.panTo([Number(k.breite), Number(k.laenge)]);
      }
    });
    effect(() => {
      const pls = this.bild.value()?.pls;
      if (pls) {
        this.farbschemaDienst.ortSetzen(Number(pls.breite), Number(pls.laenge));
      }
    });
    neuLaden(
      () => {
        this.lage.reload();
        this.bild.reload();
        if (this.an('photos')) {
          this.fotos.reload();
        }
        this.uebung.reload();
        if (this.an('cc')) {
          this.konzepte.reload();
        }
      },
      () => this.id(),
    );
    // Standorte der Einsatzkräfte: Abfrage alle 15 s, solange die Karte offen ist (ADR 0020)
    const zeitgeber = setInterval(() => {
      this.jetzt.set(Math.floor(Date.now() / 1000));
      if (document.visibilityState === 'visible') {
        this.lage.reload();
        this.uebung.reload();
        if (this.an('cc')) {
          this.konzepte.reload();
        }
        if (this.lage.value()?.gemeinsam && !this.lage.value()?.gemeinsam?.beendet) {
          this.partner.reload();
        }
        if (this.an('veh')) {
          this.fahrzeuge.reload();
        }
      }
    }, 15_000);
    // Helikopter im eingestellten Intervall, Messwerte alle 2½ Minuten (der Server hält sie zwischen)
    let sekunden = 0;
    const sekundentakt = setInterval(() => {
      sekunden++;
      if (document.visibilityState !== 'visible') {
        return;
      }
      const h = this.heli.value();
      if (h?.an && h.sichtbar && sekunden % Math.max(5, Number(h.intervallS)) === 0) {
        this.heli.reload();
      }
      // Der Server prüft dabei auch die Pegelwarnung (PA-18), höchstens alle 5 Minuten
      if (sekunden % 150 === 0 && this.an('hydro')) {
        this.pegel.reload();
      }
      // Fliessgeschwindigkeit: alle 5 Minuten, solange die Kennlinie berechnet wird alle 20 s (PA-12)
      const fz = this.fliessVorhersage.value()?.zustand;
      if (
        this.an('hydro') &&
        this.an('flow') &&
        (sekunden % 300 === 0 || (fz === 'berechnung' && sekunden % 20 === 0))
      ) {
        this.fliessVorhersage.reload();
        if (sekunden % 900 === 0) {
          this.stationsgeschwindigkeiten.reload();
        }
      }
      if (sekunden % 120 === 0 && this.an('meteo')) {
        this.unwetterEinsatz.reload();
        if (sekunden % 600 === 0) {
          this.unwetterKarte.reload();
        }
      }
    }, 1000);
    effect(() => this.sicherheit.einsatzId.set(this.id()));
    inject(DestroyRef).onDestroy(() => {
      clearInterval(zeitgeber);
      clearInterval(sekundentakt);
      this.karte()?.remove();
    });

    afterNextRender(() => this.karteAnlegen());

    effect(() => this.grundkarteZeigen());
    effect(() => this.gebietZeichnen());
    effect(() => this.absucheZeichnen());
    effect(() => this.markierungenZeichnen());
    effect(() => this.standorteZeichnen());
    effect(() => this.personenZeichnen());
    effect(() => this.kegelZeichnen());
    effect(() => this.objekteZeichnen());
    effect(() => this.pegelZeichnen());
    effect(() => this.unwetterZeichnen());
    effect(() => this.heliZeichnen());
    effect(() => this.fahrzeugeZeichnen());
    effect(() => this.partnerZeichnen());
    effect(() => this.fotosZeichnen());
    effect(() => this.uebungZeichnen());
    effect(() => this.konzeptZeichnen());
    effect(() => this.anschlussPruefen());
    effect(() => this.einpassen());
  }

  protected an(funktion: string): boolean {
    return !!this.lage.value()?.funktionen.includes(funktion);
  }

  protected name(r: { name: string | null; nummer: number | string }): string {
    return rettlingName(r, this.text('lage.unbekannt'));
  }

  private text(k: string, p?: Record<string, unknown>): string {
    return this.transloco.translate(k, p);
  }

  protected umschalten(f: Fenster): void {
    this.fenster.set(this.fenster() === f ? null : f);
  }

  /* ---------- Karte ---------- */

  private karteAnlegen(): void {
    // KA-04: drehbar mit zwei Fingern, Shift + Mausrad und dem Kompassknopf (Klick richtet nach Norden)
    const m = L.map(this.element().nativeElement, {
      zoomControl: false,
      attributionControl: true,
      rotate: true,
      touchRotate: true,
      shiftKeyRotate: true,
      rotateControl: { position: 'bottomright', closeOnZeroBearing: true },
    } as L.MapOptions).setView([46.8, 8.2], 8);
    L.control.zoom({ position: 'bottomright' }).addTo(m);
    L.control.scale({ imperial: false, position: 'bottomright' }).addTo(m);
    for (const e of [...EBENEN, 'pls', 'uebung', 'konzept']) {
      const g = L.layerGroup();
      this.ebenenGruppen.set(e, g);
      if (e === 'pls' || e === 'uebung' || e === 'konzept' || this.sichtbar().has(e as Ebene)) {
        g.addTo(m);
      }
    }
    m.on('click', (e: L.LeafletMouseEvent) => this.klick({ lat: e.latlng.lat, lon: e.latlng.lng }));
    m.on('zoomend moveend', () => this.zoom.set(m.getZoom()));
    m.on('dragstart', () => {
      this.folgen.set(null);
      this.autoUebersicht.set(false);
    });
    this.zoom.set(m.getZoom());
    this.karte.set(m);
  }

  private gruppe(e: string): L.LayerGroup {
    return this.ebenenGruppen.get(e)!;
  }

  private grundkarteZeigen(): void {
    const m = this.karte();
    const e = this.bild.value()?.einstellungen;
    if (!m || !e?.karten.length) {
      return;
    }
    const k =
      e.karten.find((x) => x.schluessel === this.karteGewaehlt()) ??
      e.karten.find((x) => x.schluessel === e.standardKarte) ??
      e.karten[0];
    if ((this.grund as (L.Layer & { _schluessel?: string }) | null)?._schluessel === k.schluessel) {
      return;
    }
    if (this.grund) {
      m.removeLayer(this.grund);
    }
    const g = grundkarte(k) as L.Layer & { _schluessel?: string };
    g._schluessel = k.schluessel;
    g.addTo(m);
    this.grund = g;
  }

  protected karteWaehlen(k: string): void {
    merken('sw_grundkarte', k);
    this.karteGewaehlt.set(k);
  }

  protected ebeneUmschalten(e: Ebene): void {
    const s = new Set(this.sichtbar());
    const m = this.karte();
    if (s.has(e)) {
      s.delete(e);
      m?.removeLayer(this.gruppe(e));
    } else {
      s.add(e);
      m?.addLayer(this.gruppe(e));
    }
    merken('sw_ebenen', [...s].join(','));
    this.sichtbar.set(s);
  }

  private klick(p: LL): void {
    const m = this.modus();
    if (!m) {
      this.auswahl.set(null);
      if (this.fenster() === 'auswahl') {
        this.fenster.set(null);
      }
      return;
    }
    if (m.art === 'standort') {
      void this.standortVonHand(p);
    } else if (m.art === 'fundort') {
      void this.fundortSpeichern(m.rettlingId, p);
    } else if (m.art === 'pls') {
      void this.plsSpeichern(m.rettlingId, m.zeit, p);
    } else if (m.art === 'markierung') {
      if (this.form === 'Punkt') {
        void this.markierungSpeichern([p]);
      } else {
        this.modus.set({ art: 'markierung', punkte: [...m.punkte, p] });
        this.entwurfZeichnen();
      }
    } else if (!m.a) {
      this.modus.set({ art: 'distanz', a: p });
      this.distanzEbene?.clearLayers();
      this.distanzEbene?.addLayer(
        L.circleMarker([p.lat, p.lon], {
          radius: 7,
          color: '#111',
          fillColor: '#fff',
          fillOpacity: 1,
        }),
      );
    } else {
      void this.distanzRechnen(m.a, p);
    }
  }

  private waehlen(a: Auswahl): void {
    if (this.modus()) {
      return;
    }
    this.auswahl.set(a);
    this.fenster.set('auswahl');
  }

  /** Punkte für den Kamerafokus (KA-05, KA-06): Suchgebiet (ganz oder ein Teilgebiet), PLS, Einsatzkräfte. */
  private fokusPunkte(art: 'alles' | 'gebiet' | 'kraefte', teil?: number): L.LatLngExpression[] {
    const g = this.gebiet();
    const b = this.bild.value();
    const pts: L.LatLngExpression[] = [];
    if (art !== 'kraefte') {
      g?.teile.forEach((t, i) => {
        if (teil != null && teil !== i) {
          return;
        }
        t.linien.forEach((l) => l.forEach((p) => pts.push([p.lat, p.lon])));
        if (t.kreis) {
          const kr = L.latLng(t.kreis.lat, t.kreis.lon).toBounds(t.kreis.r * 2);
          pts.push(kr.getSouthWest(), kr.getNorthEast());
        }
      });
      if (teil == null) {
        if (b?.pls) {
          pts.push([Number(b.pls.breite), Number(b.pls.laenge)]);
        }
        b?.rettlingPls.forEach((r) => pts.push([Number(r.breite), Number(r.laenge)]));
      }
    }
    if (art !== 'gebiet') {
      this.lage.value()?.einsatzkraefte.forEach((k) => {
        if (k.breite != null && k.laenge != null) {
          pts.push([Number(k.breite), Number(k.laenge)]);
        }
      });
    }
    return pts;
  }

  private fokusSetzen(pts: L.LatLngExpression[]): boolean {
    const m = this.karte();
    if (!m || !pts.length) {
      return false;
    }
    untracked(() => m.fitBounds(L.latLngBounds(pts), { padding: [40, 40], maxZoom: 15 }));
    return true;
  }

  /** Startansicht (KA-05): einmal über alle aktiven Positionen; danach Auto-Übersicht, solange eingeschaltet. */
  private einpassen(): void {
    const m = this.karte();
    const b = this.bild.value();
    this.gebiet();
    this.lage.value();
    if (!m || !b) {
      return;
    }
    if (this.eingepasst && !this.autoUebersicht()) {
      return;
    }
    if (this.fokusSetzen(this.fokusPunkte('alles'))) {
      this.eingepasst = true;
    }
  }

  protected gebietZeigen(): void {
    this.fokus('gebiet');
  }

  /** Kamerafokus (KA-06). */
  protected fokus(art: 'gebiet' | 'kraefte' | 'auto', teil?: number): void {
    this.fenster.set(null);
    this.folgen.set(null);
    if (art === 'auto') {
      this.autoUebersicht.set(true);
      this.fokusSetzen(this.fokusPunkte('alles'));
      return;
    }
    this.autoUebersicht.set(false);
    this.fokusSetzen(this.fokusPunkte(art, teil));
  }

  /* ---------- Zeichnen ---------- */

  private gebietZeichnen(): void {
    const m = this.karte();
    const g = this.gebiet();
    const b = this.bild.value();
    if (!m) {
      return;
    }
    const z = this.gruppe('gebiet');
    z.clearLayers();
    g?.teile.forEach((t) => {
      if (t.kreis) {
        z.addLayer(
          L.circle([t.kreis.lat, t.kreis.lon], {
            radius: t.kreis.r,
            color: GEBIET,
            weight: 2,
            fillOpacity: 0.12,
            dashArray: '6',
            interactive: false,
          }),
        );
      }
      t.flaechen.forEach((f) =>
        z.addLayer(
          L.polygon(
            f.map((p) => [p.lat, p.lon]),
            { color: GEBIET, weight: 1, fillOpacity: 0.28, interactive: false },
          ),
        ),
      );
      t.linien.forEach((l) =>
        z.addLayer(
          L.polyline(
            l.map((p) => [p.lat, p.lon]),
            { color: GEBIET, weight: 3, interactive: false },
          ),
        ),
      );
    });
    const pls = this.gruppe('pls');
    pls.clearLayers();
    const l = this.lage.value();
    const verborgen = this.markierungenAus();
    if (b?.pls && !verborgen.has('pls:einsatz')) {
      pls.addLayer(
        this.textMarker(
          [Number(b.pls.breite), Number(b.pls.laenge)],
          'PLS',
          '#c0392b',
          this.text('lage.pls_einsatz'),
        ),
      );
    }
    b?.rettlingPls.forEach((r) => {
      if (verborgen.has('pls:' + r.rettlingId)) {
        return;
      }
      const rt = l?.rettlinge.find((x) => x.id === r.rettlingId);
      pls.addLayer(
        this.textMarker(
          [Number(r.breite), Number(r.laenge)],
          'PLS',
          '#8e44ad',
          rt ? this.name(rt) : '',
        ),
      );
    });
  }

  private absucheZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('absuche');
    z.clearLayers();
    const segs = this.segs();
    if (!segs.length) {
      return;
    }
    const jetzt = this.jetzt();
    const stunden = Number(this.bild.value()?.absuche?.verblassen ?? 6);
    const runs = strecken(segs);
    for (const s of segs) {
      const alter = s.at ? (jetzt - s.at) / 3600 : 0;
      const stil: L.PolylineOptions = s.at
        ? { color: '#1e9e4a', weight: 7, opacity: Math.max(0.35, 1 - alter / Math.max(1, stunden)) }
        : { color: '#8a8f98', weight: 5, opacity: 0.8, dashArray: '4 6' };
      const linie = L.polyline(
        s.pts.map((p) => [p.lat, p.lon]),
        stil,
      );
      linie.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        const r = runs.get(s.k)!;
        this.waehlen({
          art: 'strecke',
          keys: r.keys,
          laenge: r.len,
          abgesucht: r.on,
          zeit: s.at,
          konto: s.konto,
        });
      });
      z.addLayer(linie);
    }
  }

  private markierungenZeichnen(): void {
    const m = this.karte();
    const b = this.bild.value();
    if (!m) {
      return;
    }
    const z = this.gruppe('markierungen');
    z.clearLayers();
    const verborgen = this.markierungenAus();
    for (const mk of b?.markierungen ?? []) {
      if (verborgen.has('mk:' + mk.id)) {
        continue;
      }
      const farbe = farbeOk(mk.farbe);
      const pts = mk.punkte.map((p) => [Number(p[0]), Number(p[1])] as [number, number]);
      let l: L.Layer;
      if (mk.form === 'Punkt') {
        const sym = symbolOk(mk.symbol)
          ? `<img src="sym/${mk.symbol}.svg" alt="" width="32" height="32" />`
          : `<span class="sw-punkt" style="background:${farbe}"></span>`;
        l = L.marker(pts[0], {
          icon: L.divIcon({
            className: 'sw-marke',
            html: `${sym}<b translate="no">${esc(mk.name)}</b>`,
            iconSize: [32, 32],
            iconAnchor: [16, 16],
          }),
        });
      } else if (mk.form === 'Linie') {
        l = L.polyline(pts, { color: farbe, weight: 4 });
      } else {
        l = L.polygon(pts, { color: farbe, weight: 2, fillOpacity: 0.2 });
      }
      l.on('click', (e) => {
        L.DomEvent.stopPropagation(e as L.LeafletEvent);
        this.waehlen({ art: 'markierung', m: mk });
      });
      z.addLayer(l);
    }
  }

  private standorteZeichnen(): void {
    const m = this.karte();
    const f = this.fest.value();
    if (!m) {
      return;
    }
    const z = this.gruppe('standorte');
    z.clearLayers();
    if (!f || !this.an('place')) {
      return;
    }
    const eingeblendet = new Set(f.kategorien.filter((k) => k.eingeblendet).map((k) => k.id));
    const sperrAus = new Set(this.bild.value()?.flusssperren?.aus ?? []);
    const namen = this.standortNamen();
    const verborgen = this.markierungenAus();
    for (const s of f.standorte) {
      if (
        !s.aktiv ||
        verborgen.has('fs:' + s.id) ||
        (s.kategorieId && !eingeblendet.has(s.kategorieId))
      ) {
        continue;
      }
      const farbe = farbeOk(s.farbe, '#1f6fd1');
      const pts = s.punkte.map((p) => [Number(p[0]), Number(p[1])] as [number, number]);
      const sperre = this.istSperre(s) && !sperrAus.has(s.id);
      const schwall = this.istSchwall(s);
      let l: L.Layer;
      if (s.form === 'Linie' && pts.length > 1) {
        l = L.polyline(pts, { color: farbe, weight: sperre ? 6 : 4 });
      } else if (s.form === 'Bereich' && pts.length > 2) {
        l = L.polygon(pts, { color: farbe, weight: 2, fillOpacity: 0.15 });
      } else {
        const k = esc(s.kuerzel?.slice(0, 4) || '●');
        l = L.marker([Number(s.breite), Number(s.laenge)], {
          icon: L.divIcon({
            className: 'sw-marke',
            html:
              `<span class="sw-kuerzel" style="background:${farbe}" translate="no">${k}</span>` +
              (schwall ? '<span class="sw-schwall" aria-hidden="true">🌊</span>' : ''),
            iconSize: [28, 28],
            iconAnchor: [14, 14],
          }),
        });
      }
      // MB-10: Namen auf der Karte (pro Gerät ausschaltbar), sonst nur beim Darüberfahren
      const punkt =
        !(s.form === 'Linie' && pts.length > 1) && !(s.form === 'Bereich' && pts.length > 2);
      l.bindTooltip(esc(s.name), {
        permanent: punkt && namen,
        direction: 'right',
        offset: punkt ? [14, 0] : [0, 0],
        className: 'sw-standortname',
      });
      l.on('click', (e) => {
        L.DomEvent.stopPropagation(e as L.LeafletEvent);
        this.waehlen({ art: 'standort', f: s });
      });
      z.addLayer(l);
    }
  }

  private kegelMarke: L.Marker | null = null;

  /** Richtungskegel (KA-17) in eigener Marke, damit der Kompass nicht alle Personen neu zeichnet. */
  private kegelZeichnen(): void {
    const m = this.karte();
    const e = this.eigenePos();
    const r = this.richtung();
    if (!m || !e || !this.kegel() || r == null) {
      this.kegelMarke?.remove();
      this.kegelMarke = null;
      return;
    }
    const w = (r * Math.PI) / 180;
    if (this.kegelMarke) {
      this.kegelMarke.setLatLng([e.lat, e.lon]);
      (this.kegelMarke as L.Marker & { setRotation(w: number): void }).setRotation(w);
      return;
    }
    this.kegelMarke = L.marker([e.lat, e.lon], {
      interactive: false,
      keyboard: false,
      rotation: w,
      rotateWithView: true,
      icon: L.divIcon({
        className: 'sw-kegel',
        html: KEGEL_SVG,
        iconSize: [80, 80],
        iconAnchor: [40, 40],
      }),
    } as L.MarkerOptions).addTo(m);
  }

  private personenZeichnen(): void {
    const m = this.karte();
    const l = this.lage.value();
    if (!m) {
      return;
    }
    const z = this.gruppe('personen');
    z.clearLayers();
    if (!l) {
      return;
    }
    const farbe = (rolle: string | null) =>
      farbeOk(l.spezialrollen.find((r) => r.id === rolle)?.farbe, '#2a7de1');
    const eigen = this.eigenePos();
    if (eigen) {
      // EK-07, EK-08: eigener Standort als blauer Punkt mit Genauigkeitskreis statt eigenem Symbol
      z.addLayer(
        L.circle([eigen.lat, eigen.lon], {
          radius: eigen.acc,
          color: '#1a73e8',
          weight: 1,
          fillOpacity: 0.12,
          interactive: false,
        }),
      );
      z.addLayer(
        L.circleMarker([eigen.lat, eigen.lon], {
          radius: 7,
          color: '#fff',
          weight: 2,
          fillColor: '#1a73e8',
          fillOpacity: 1,
          interactive: false,
        }),
      );
    }
    for (const k of l.einsatzkraefte) {
      if (k.breite == null || k.laenge == null || (eigen && k.kontoId === l.ich.kontoId)) {
        continue;
      }
      const p = { lat: Number(k.breite), lon: Number(k.laenge) };
      const mk = this.textMarker(
        [p.lat, p.lon],
        k.name.slice(0, 2).toUpperCase(),
        farbe(k.spezialrolleId),
        k.name,
      );
      const wz = this.wasserzeitJe().get(k.kontoId);
      if (wz) {
        z.addLayer(
          L.marker([p.lat, p.lon], {
            interactive: false,
            keyboard: false,
            icon: L.divIcon({
              className: 'sw-wz-chip stufe' + wz.stufe,
              html: esc(wz.text),
              iconSize: [52, 18],
              iconAnchor: [26, -16],
            }),
          }),
        );
      }
      mk.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        this.waehlen({
          art: 'person',
          name: k.name,
          p,
          zeit: k.standortZeit,
          kontoId: k.kontoId,
        });
      });
      z.addLayer(mk);
    }
    for (const x of l.externe) {
      if (x.breite == null || x.laenge == null) {
        continue;
      }
      const p = { lat: Number(x.breite), lon: Number(x.laenge) };
      const mk = this.textMarker(
        [p.lat, p.lon],
        (x.kuerzel || x.name).slice(0, 3),
        farbeOk(x.farbe, '#555'),
        x.name,
        true,
      );
      mk.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        this.waehlen({ art: 'person', name: x.name, p, zeit: null, externId: x.id });
      });
      z.addLayer(mk);
    }
    for (const r of l.rettlinge) {
      if (r.breite == null || r.laenge == null) {
        continue;
      }
      const p = { lat: Number(r.breite), lon: Number(r.laenge) };
      const mk = this.textMarker(
        [p.lat, p.lon],
        'R' + r.nummer,
        r.gerettet ? '#1e9e4a' : '#d35400',
        this.name(r),
      );
      mk.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        this.waehlen({ art: 'person', name: this.name(r), p, zeit: null, rettlingId: r.id });
      });
      z.addLayer(mk);
    }
  }

  /** Objekte am Gewässer (KA-16): Kacheln von 0,1° im sichtbaren Ausschnitt, ab Zoom 13. */
  private objekteZeichnen(): void {
    const m = this.karte();
    const zoom = this.zoom();
    this.kachelVersion();
    const arten = new Set(this.bild.value()?.einstellungen.objektartenImEinsatz ?? []);
    if (!m || !this.sichtbar().has('objekte')) {
      return;
    }
    const z = this.gruppe('objekte');
    z.clearLayers();
    if (zoom < 13 || !arten.size) {
      return;
    }
    const b = untracked(() => m.getBounds());
    for (let x = Math.floor(b.getWest() * 10); x <= Math.floor(b.getEast() * 10); x++) {
      for (let y = Math.floor(b.getSouth() * 10); y <= Math.floor(b.getNorth() * 10); y++) {
        const k = x + ':' + y;
        const c = this.kacheln.get(k);
        if (!c) {
          this.kacheln.set(k, 'laedt');
          void this.api.invoke(objektkachelAbfragen, { x, y }).then(
            (r) => {
              this.kacheln.set(k, r.objekte);
              this.kachelVersion.update((v) => v + 1);
            },
            () => this.kacheln.delete(k),
          );
          continue;
        }
        if (c === 'laedt') {
          continue;
        }
        for (const o of c) {
          if (!arten.has(o.art)) {
            continue;
          }
          const mk = L.circleMarker([Number(o.breite), Number(o.laenge)], {
            radius: 6,
            color: '#0b5394',
            weight: 2,
            fillColor: '#fff',
            fillOpacity: 0.9,
          });
          mk.on('click', (e) => {
            L.DomEvent.stopPropagation(e);
            this.waehlen({ art: 'objekt', o });
          });
          z.addLayer(mk);
        }
      }
    }
  }

  private pegelZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('pegel');
    z.clearLayers();
    for (const s of this.pegel.value()?.stationen ?? []) {
      const farbe = ['#2e7d32', '#9ccc65', '#fbc02d', '#ef6c00', '#c62828'][
        Math.min(4, Math.max(0, Number(s.gefahrenstufe ?? 1) - 1))
      ];
      const mk = this.textMarker(
        [Number(s.breite), Number(s.laenge)],
        '≈',
        farbe,
        `${s.gewaesser}, ${s.name}`,
      );
      mk.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        this.waehlen({ art: 'station', s });
      });
      z.addLayer(mk);
    }
  }

  /** Warngebiete eingefärbt nach Stufe, künftige gestrichelt, ⚠ in der Mitte öffnet die Details (UW-01). */
  private unwetterZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('unwetter');
    z.clearLayers();
    const u = this.unwetterKarte.value();
    if (!u) {
      return;
    }
    const aus = this.unwetterAus();
    const gebiete = new Map(u.gebiete.map((g) => [g.schluessel, g]));
    const sprache = this.transloco.getActiveLang();
    // höhere Stufen zuletzt, damit sie oben liegen
    const warnungen = [...u.warnungen]
      .filter((w) => !aus.has(w.typ))
      .sort((a, b) => Number(a.stufe) - Number(b.stufe));
    for (const w of warnungen) {
      const farbe = unwetterFarbe(Number(w.stufe));
      const kuenftig = unwetterKuenftig(w);
      for (const k of w.gebiete) {
        const g = gebiete.get(k);
        if (!g) {
          continue;
        }
        const ringe = g.ringe.map((r) =>
          r.map((p) => [Number(p[0]), Number(p[1])] as L.LatLngTuple),
        );
        const poly = L.polygon(ringe, {
          color: farbe,
          weight: 2,
          fillColor: farbe,
          fillOpacity: kuenftig ? 0.08 : 0.18,
          dashArray: kuenftig ? '6 6' : undefined,
          interactive: false,
        });
        z.addLayer(poly);
        const titel = unwetterText(w, sprache)?.ereignis || this.text('unwetter.typ.' + w.typ);
        const mk = this.textMarker(
          poly.getBounds().getCenter(),
          '⚠',
          farbe,
          `${titel} (${g.name})`,
        );
        mk.on('click', (e) => {
          L.DomEvent.stopPropagation(e);
          this.waehlen({ art: 'unwetter', w });
        });
        z.addLayer(mk);
      }
    }
  }

  protected unwetterTypUmschalten(typ: string): void {
    const n = new Set(this.unwetterAus());
    if (!n.delete(typ)) {
      n.add(typ);
    }
    merken('sw_unwetter_aus', [...n].join(','));
    this.unwetterAus.set(n);
  }

  protected aufklappen(g: Gruppe): void {
    const n = new Set(this.offen());
    if (!n.delete(g)) {
      n.add(g);
    }
    merken('sw_ansicht_offen', [...n].join(','));
    this.offen.set(n);
  }

  protected partnerUmschalten(organisation: string): void {
    const n = new Set(this.partnerAus());
    if (!n.delete(organisation)) {
      n.add(organisation);
    }
    this.partnerAus.set(n);
  }

  protected partnerZeigen(p: {
    breite?: number | string | null;
    laenge?: number | string | null;
  }): void {
    if (p.breite == null || p.laenge == null) {
      return;
    }
    this.karte()?.setView([Number(p.breite), Number(p.laenge)], Math.max(this.zoom(), 16));
    if (window.matchMedia('(max-width: 700px)').matches) {
      this.fenster.set(null);
    }
  }

  /** Lage der Partner gestrichelt und mit Organisation im Titel; nur lesend (PO-06). */
  private partnerZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('partner');
    z.clearLayers();
    for (const o of (this.partner.value() ?? []) as PartnerlageDto[]) {
      if (o.fehler || this.partnerAus().has(o.organisation)) {
        continue;
      }
      const titel = (name: string) => `${name} (${o.organisation})`;
      const punkt = (p: (number | string)[]) => [Number(p[0]), Number(p[1])] as [number, number];
      for (const s of o.standorte) {
        const farbe = farbeOk(s.farbe, '#1f6fd1');
        const pts = s.punkte.map(punkt);
        z.addLayer(
          s.form === 'Linie' && pts.length > 1
            ? L.polyline(pts, { color: farbe, weight: 3, dashArray: '6 4' })
            : s.form === 'Bereich' && pts.length > 2
              ? L.polygon(pts, { color: farbe, weight: 2, dashArray: '6 4', fillOpacity: 0.1 })
              : this.textMarker(
                  [Number(s.breite), Number(s.laenge)],
                  (s.kuerzel || '●').slice(0, 4),
                  farbe,
                  titel(s.name),
                ),
        );
      }
      for (const mk of o.markierungen) {
        const farbe = farbeOk(mk.farbe);
        const pts = mk.punkte.map(punkt);
        if (mk.form === 'Punkt' && pts.length) {
          z.addLayer(this.textMarker(pts[0], '◆', farbe, titel(mk.name)));
        } else if (mk.form === 'Linie' && pts.length > 1) {
          z.addLayer(
            L.polyline(pts, { color: farbe, weight: 3, dashArray: '6 4' }).bindTooltip(
              esc(titel(mk.name)),
            ),
          );
        } else if (pts.length > 2) {
          z.addLayer(
            L.polygon(pts, {
              color: farbe,
              weight: 2,
              dashArray: '6 4',
              fillOpacity: 0.1,
            }).bindTooltip(esc(titel(mk.name))),
          );
        }
      }
      if (o.pls) {
        z.addLayer(
          this.textMarker(
            [Number(o.pls.breite), Number(o.pls.laenge)],
            'PLS',
            '#ff4d2e',
            titel('PLS'),
          ),
        );
      }
      const personen: {
        name: string;
        kurz: string;
        farbe: string;
        b?: number | string | null;
        l?: number | string | null;
        zeit: string | null;
      }[] = [
        ...o.einsatzkraefte.map((k) => ({
          name: k.name,
          kurz: k.name.slice(0, 2).toUpperCase(),
          farbe: farbeOk(k.farbe, '#7a7a7a'),
          b: k.breite,
          l: k.laenge,
          zeit: k.standortZeit ?? null,
        })),
        ...o.externe.map((x) => ({
          name: x.name,
          kurz: (x.kuerzel || x.name).slice(0, 3),
          farbe: farbeOk(x.farbe, '#555'),
          b: x.breite,
          l: x.laenge,
          zeit: null,
        })),
      ];
      for (const k of personen) {
        if (k.b == null || k.l == null) {
          continue;
        }
        const p = { lat: Number(k.b), lon: Number(k.l) };
        const mk = this.textMarker([p.lat, p.lon], k.kurz, k.farbe, titel(k.name));
        mk.on('click', (e) => {
          L.DomEvent.stopPropagation(e);
          this.waehlen({ art: 'person', name: titel(k.name), p, zeit: k.zeit });
        });
        z.addLayer(mk);
      }
    }
  }

  private heliZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('helikopter');
    z.clearLayers();
    const h = this.heli.value();
    if (!h?.an) {
      return;
    }
    for (const lf of h.luftfahrzeuge) {
      if (lf.spur.length > 1) {
        z.addLayer(
          L.polyline(
            lf.spur.map((p) => [Number(p.breite), Number(p.laenge)] as [number, number]),
            {
              color: lf.rettung ? '#c62828' : '#6a1b9a',
              weight: 2,
              dashArray: '4 4',
              interactive: false,
            },
          ),
        );
      }
      const kurs = Number(lf.kurs ?? 0);
      const mk = L.marker([Number(lf.breite), Number(lf.laenge)], {
        title: lf.rettung || lf.rufzeichen || lf.hex,
        icon: L.divIcon({
          className: 'sw-marke',
          html: `<span class="sw-heli" style="background:${lf.rettung ? '#c62828' : '#6a1b9a'};transform:rotate(${Number.isFinite(kurs) ? kurs : 0}deg)" translate="no">✈</span>`,
          iconSize: [30, 30],
          iconAnchor: [15, 15],
        }),
      });
      mk.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        this.waehlen({ art: 'heli', h: lf });
      });
      z.addLayer(mk);
    }
  }

  /** Fahrzeuge: ein Marker je Verbund an der Spitze, aufgenommene im Popup (FZ-07, FZ-10). */
  private fahrzeugeZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('fahrzeuge');
    z.clearLayers();
    const d = this.fahrzeuge.value();
    if (!d?.sichtbar) {
      return;
    }
    const jetzt = this.jetzt();
    for (const f of d.fahrzeuge) {
      if (f.traegerId || f.breite === null || f.laenge === null) {
        continue;
      }
      const alt = f.gesehen ? (jetzt - sek(f.gesehen)) / 60 : Infinity;
      const blass = alt > Number(d.blassMin);
      const kurz = esc(f.kuerzel || f.name.slice(0, 3));
      const zahl = this.kette(f.id).length;
      const mk = L.marker([Number(f.breite), Number(f.laenge)], {
        title: f.name,
        opacity: blass ? 0.45 : 1,
        icon: L.divIcon({
          className: 'sw-marke',
          html: `<span class="sw-kuerzel${f.nichtEinsatzbereit ? ' sw-gesperrt' : ''}" style="background:${farbeOk(f.farbe, '#1565c0')}" translate="no">🚐 ${kurz}${zahl ? ' +' + zahl : ''}</span>`,
          iconSize: undefined,
          iconAnchor: [14, 14],
        }),
      });
      mk.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        this.waehlen({ art: 'fahrzeug', f });
      });
      z.addLayer(mk);
    }
  }

  /** Alle Fahrzeuge, die (auch über Zwischenstufen) auf einem Fahrzeug liegen. */
  private kette(id: string): FahrzeugLageDto[] {
    const alle = this.fahrzeuge.value()?.fahrzeuge ?? [];
    const aus: FahrzeugLageDto[] = [];
    const offen = [id];
    while (offen.length && aus.length < alle.length) {
      const t = offen.shift();
      for (const f of alle.filter((x) => x.traegerId === t)) {
        aus.push(f);
        offen.push(f.id);
      }
    }
    return aus;
  }

  protected geladen(id: string): string {
    return this.kette(id)
      .map((f) => f.name)
      .join(', ');
  }

  protected fahrzeugName(id: string): string {
    return this.fahrzeuge.value()?.fahrzeuge.find((f) => f.id === id)?.name ?? '?';
  }

  protected personenNamen(ids: string[]): string {
    const k = this.lage.value()?.einsatzkraefte ?? [];
    return ids.map((id) => k.find((x) => x.kontoId === id)?.name ?? '?').join(', ');
  }

  protected async fahrzeugVerladen(f: FahrzeugLageDto, traegerId: string | null): Promise<void> {
    const p = this.params();
    if (!p || traegerId === '') {
      return;
    }
    const ok = await this.aktion.ausfuehren(null, () =>
      this.api.invoke(fahrzeugImEinsatzVerladen, {
        ...p,
        fahrzeug: f.id,
        body: { traegerId },
      }),
    );
    if (ok) {
      this.fenster.set(null);
      this.fahrzeuge.reload();
    }
  }

  private fotosZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('fotos');
    z.clearLayers();
    for (const f of this.fotos.value()?.fotos ?? []) {
      if (f.breite === null || f.laenge === null) {
        continue;
      }
      const mk = this.textMarker(
        [Number(f.breite), Number(f.laenge)],
        '📷',
        '#455a64',
        f.bemerkung ?? f.person,
      );
      mk.on('click', (e) => {
        L.DomEvent.stopPropagation(e);
        this.fotoGewaehlt.set(f.id);
        this.fenster.set('fotos');
      });
      z.addLayer(mk);
    }
  }

  /**
   * Vorschau der Übungselemente für die Übungsleitung (UE-02): Farbe je Art, Sichtungen gestrichelt zu ihrem
   * Rettling, freigegebene blass.
   */
  private uebungZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('uebung');
    z.clearLayers();
    const u = this.uebung.value();
    if (!u?.leitung) {
      return;
    }
    const t = (k: string) => this.text(k);
    for (const e of u.elemente) {
      const ort = elementOrt(e, u.elemente);
      if (!ort) {
        continue;
      }
      const art = ARTEN[e.daten.art as keyof typeof ARTEN] ?? { symbol: '?', farbe: '#666' };
      const mk = this.textMarker(ort, art.symbol, art.farbe, elementTitel(e, u.elemente, t));
      mk.setOpacity(e.freigegeben ? 0.4 : 0.9);
      mk.on('click', (ev) => {
        L.DomEvent.stopPropagation(ev);
        this.fenster.set('uebung');
      });
      z.addLayer(mk);
      const bezug = e.daten.art === 'sichtung' && e.daten.bezugId;
      const ziel = bezug ? u.elemente.find((x) => x.id === bezug) : undefined;
      const zielOrt = ziel ? elementOrt(ziel, u.elemente) : null;
      if (zielOrt) {
        z.addLayer(
          L.polyline([ort, zielOrt], {
            color: art.farbe,
            weight: 2,
            dashArray: '6 6',
            opacity: e.freigegeben ? 0.3 : 0.8,
          }),
        );
      }
    }
  }

  /** Vorschau eines Konzepts: Geltungsbereich und Elemente gestrichelt (KZ-05). */
  private konzeptZeichnen(): void {
    const m = this.karte();
    if (!m) {
      return;
    }
    const z = this.gruppe('konzept');
    z.clearLayers();
    const id = this.konzeptVorschau();
    const k = id ? this.konzepte.value()?.konzepte.find((x) => x.id === id) : undefined;
    if (!k) {
      return;
    }
    const pt = (p: (number | string)[]) => L.latLng(Number(p[0]), Number(p[1]));
    const stil = { color: '#2563eb', weight: 2, dashArray: '6 6', fillOpacity: 0.06 };
    if (k.geltung === 'bereich') {
      z.addLayer(L.polygon(k.bereich.map(pt), stil));
    } else {
      for (const l of k.linien) {
        const pts = l.map((p) => ({ lat: Number(p[0]), lon: Number(p[1]) }));
        if (pts.length > 1) {
          z.addLayer(
            L.polygon(
              korridor(pts, Number(k.puffer)).map((q) => L.latLng(q.lat, q.lon)),
              stil,
            ),
          );
        }
      }
    }
    for (const e of k.elemente) {
      if (k.geladen.includes(e.id) || !e.punkte.length) {
        continue;
      }
      const farbe = farbeOk(e.farbe);
      const strich = { color: farbe, weight: 3, dashArray: '6 6', fillOpacity: 0.1 };
      const titel = esc(e.name || this.text('konzepte.art_' + e.art));
      if (e.art === 'bereich') {
        z.addLayer(L.polygon(e.punkte.map(pt), strich).bindTooltip(titel));
      } else if (e.art === 'linie') {
        z.addLayer(L.polyline(e.punkte.map(pt), strich).bindTooltip(titel));
      } else {
        z.addLayer(L.circleMarker(pt(e.punkte[0]), { ...strich, radius: 9 }).bindTooltip(titel));
      }
    }
    const g = L.featureGroup(z.getLayers());
    if (g.getBounds().isValid()) {
      m.fitBounds(g.getBounds(), { padding: [40, 40], maxZoom: 16 });
    }
  }

  /** Anschlusskonzepte: erreicht das Suchgebiet einen weiteren Geltungsbereich, meldet die Leitung es (KZ-08). */
  private anschlussPruefen(): void {
    const s = this.gebiet();
    const k = this.konzepte.value();
    const p = this.params();
    if (!s || !k?.leitung || !k.anschlussVorschlagen || !this.leitung() || !p) {
      return;
    }
    for (const c of k.konzepte) {
      if (
        c.zustand !== 'passend' ||
        c.trifft ||
        this.anschlussGemeldet.has(c.id) ||
        !erreicht(s, c)
      ) {
        continue;
      }
      this.anschlussGemeldet.add(c.id);
      void this.api
        .invoke(konzeptAnschluss, { mandant: p.mandant, einsatzId: p.id, konzeptId: c.id })
        .then(
          (neu) => this.konzepte.set(neu),
          () => this.anschlussGemeldet.delete(c.id),
        );
    }
  }

  protected konzepteNeu(neu: EinsatzkonzepteDto): void {
    this.konzepte.set(neu);
    this.lage.reload();
    this.bild.reload();
  }

  protected konzeptName(id: string | null | undefined): string | null {
    return (id && this.konzepte.value()?.konzepte.find((k) => k.id === id)?.name) || null;
  }

  protected besetzt(mk: MarkierungDto): string[] | null {
    return besetzung(mk, this.lage.value()?.einsatzkraefte ?? []);
  }

  protected uebungNeu(): void {
    this.uebung.reload();
    this.lage.reload();
    this.bild.reload();
  }

  protected fotoZeigen(f: FotoDto): void {
    if (f.breite === null || f.laenge === null) {
      return;
    }
    this.fotoGewaehlt.set(f.id);
    this.karte()?.setView([Number(f.breite), Number(f.laenge)], Math.max(this.zoom(), 16));
  }

  protected pegelText(w: PegelwarnungDto): string {
    return warnungText(w, (k, p) => this.text(k, p));
  }

  protected ortZeigen(o: { breite: number | string; laenge: number | string }): void {
    this.karte()?.setView([Number(o.breite), Number(o.laenge)], Math.max(this.zoom(), 14));
  }

  protected stationZeigen(s: MessstationDto): void {
    this.karte()?.setView([Number(s.breite), Number(s.laenge)], Math.max(this.zoom(), 13));
    this.waehlen({ art: 'station', s });
  }

  protected async heliSchalten(an: boolean): Promise<void> {
    const p = this.params();
    if (!p) {
      return;
    }
    const ok = await this.aktion.ausfuehren(null, () =>
      this.api.invoke(helikopterSchalten, { ...p, body: { an } }),
    );
    if (ok) {
      this.heli.reload();
    }
  }

  private textMarker(
    p: L.LatLngExpression,
    kurz: string,
    farbe: string,
    titel: string,
    eckig = false,
  ): L.Marker {
    return L.marker(p, {
      title: titel,
      icon: L.divIcon({
        className: 'sw-marke',
        html: `<span class="sw-kuerzel${eckig ? ' eckig' : ''}" style="background:${farbeOk(farbe)}" translate="no">${esc(kurz)}</span>`,
        iconSize: [30, 30],
        iconAnchor: [15, 15],
      }),
    });
  }

  private entwurfZeichnen(): void {
    const m = this.modus();
    const k = this.karte();
    if (!k) {
      return;
    }
    this.distanzEbene ??= L.layerGroup().addTo(k);
    this.distanzEbene.clearLayers();
    if (m?.art !== 'markierung' || !m.punkte.length) {
      return;
    }
    const pts = m.punkte.map((p) => [p.lat, p.lon] as [number, number]);
    const farbe = farbeOk(this.markierungFarbe);
    this.distanzEbene.addLayer(
      this.form === 'Bereich'
        ? L.polygon(pts, { color: farbe, dashArray: '5' })
        : L.polyline(pts, { color: farbe, dashArray: '5' }),
    );
    pts.forEach((p) => this.distanzEbene!.addLayer(L.circleMarker(p, { radius: 4, color: farbe })));
  }

  /* ---------- Anzeigen ---------- */

  /** ETA: wann das Suchgebiet die Stelle flussabwärts erreicht (SG-15). */
  protected eta(punkte: (number | string)[][]): string {
    const g = this.gebiet();
    if (!g) {
      return '';
    }
    let best: { zeit: number } | null = null;
    for (const p of punkte) {
      const e = g.eta({ lat: Number(p[0]), lon: Number(p[1]) });
      if (e === 'drinnen') {
        return this.text('lage.eta_drinnen');
      }
      if (e && (!best || e.zeit < best.zeit)) {
        best = e;
      }
    }
    if (!best) {
      return '';
    }
    const uhr = new Date(best.zeit * 1000).toLocaleTimeString(this.transloco.getActiveLang(), {
      hour: '2-digit',
      minute: '2-digit',
    });
    return this.text('lage.eta', { uhr, dauer: this.dauer(Math.max(0, best.zeit - this.jetzt())) });
  }

  protected dauer(s: number): string {
    const min = Math.round(s / 60);
    return min < 60
      ? this.text('lage.minuten', { n: min })
      : this.text('lage.stunden', {
          h: Math.floor(min / 60),
          m: String(min % 60).padStart(2, '0'),
        });
  }

  protected kontoName(id: string | null): string {
    return (
      this.lage.value()?.einsatzkraefte.find((k) => k.kontoId === id)?.name ??
      this.text('lage.einsatzleitung')
    );
  }

  protected istSperre(f: FesterStandortDto): boolean {
    const sperrend = new Set(
      (this.fest.value()?.eigenschaften ?? [])
        .filter((e) => e.wirkung === 'Sperre')
        .map((e) => e.id),
    );
    return f.eigenschaften.some((e) => sperrend.has(e));
  }

  /** Schwallbetrieb (PA-20): Pegel und Abfluss können plötzlich steigen. */
  protected istSchwall(f: FesterStandortDto): boolean {
    const schwall = new Set(
      (this.fest.value()?.eigenschaften ?? [])
        .filter((e) => e.wirkung === 'Schwall')
        .map((e) => e.id),
    );
    return f.eigenschaften.some((e) => schwall.has(e));
  }

  protected sperreAus(id: string): boolean {
    return !!this.bild.value()?.flusssperren?.aus.includes(id);
  }

  protected eigenschaften(f: FesterStandortDto): string {
    const alle = this.fest.value()?.eigenschaften ?? [];
    return f.eigenschaften
      .map((id) => alle.find((e) => e.id === id))
      .filter((e) => !!e)
      .map((e) => (e.symbol ? e.symbol + ' ' : '') + e.name)
      .join(', ');
  }

  protected plsVorhanden(): boolean {
    const b = this.bild.value();
    return this.plsFuer ? !!b?.rettlingPls.some((r) => r.rettlingId === this.plsFuer) : !!b?.pls;
  }

  /* ---------- Aktionen ---------- */

  protected modusEnde(): void {
    this.modus.set(null);
    this.distanzEbene?.clearLayers();
    this.element().nativeElement.style.cursor = '';
  }

  protected modusStart(m: Modus): void {
    this.fenster.set(null);
    this.auswahl.set(null);
    this.modus.set(m);
    this.element().nativeElement.style.cursor = 'crosshair';
  }

  protected plsStarten(): void {
    const zeit = this.plsZeit ? new Date(this.plsZeit).toISOString() : null;
    this.modusStart({ art: 'pls', rettlingId: this.plsFuer, zeit });
  }

  private async plsSpeichern(rettlingId: string | null, zeit: string | null, p: LL): Promise<void> {
    const body = { breite: p.lat, laenge: p.lon, zeit };
    const ok = await this.aktion.ausfuehren('lage.gespeichert', () =>
      rettlingId
        ? this.api.invoke(rettlingPlsSetzen, { ...this.params()!, rettlingId, body })
        : this.api.invoke(plsSetzen, { ...this.params()!, body }),
    );
    this.modusEnde();
    if (ok) {
      this.eingepasst = false;
      this.bild.reload();
    }
  }

  protected async plsEntfernen(): Promise<void> {
    const r = this.plsFuer;
    if (
      await this.aktion.ausfuehren('lage.gespeichert', () =>
        r
          ? this.api.invoke(rettlingPlsEntfernen, { ...this.params()!, rettlingId: r })
          : this.api.invoke(plsEntfernen, this.params()!),
      )
    ) {
      this.bild.reload();
    }
  }

  protected fliessVorbereiten(): void {
    const f = this.fliess();
    this.fliessKmh = f == null ? null : Math.round(vonMs(f, this.einheiten.einheit()) * 10) / 10;
    this.fenster.set('fliess');
  }

  /** Vorschlag der Kennlinie (Mitte der Driftspanne) als Fliessgeschwindigkeit setzen (PA-10). */
  protected vorschlagUebernehmen(ms: number): void {
    this.fliessKmh = Math.round(vonMs(ms, this.einheiten.einheit()) * 10) / 10;
    const d = this.fliessVorhersage.value();
    void this.fliessSetzen(
      ms,
      this.text('fliess.quelle_text', { station: d ? `${d.gewaesser}, ${d.name}` : '' }),
    );
  }

  protected async kennlinieZeigen(station: string): Promise<void> {
    const p = this.params();
    if (!p) {
      return;
    }
    try {
      this.kennlinie.set(await this.api.invoke(kennlinieAbfragen, { mandant: p.mandant, station }));
    } catch {
      this.kennlinie.set(null);
    }
  }

  protected stationsgeschwindigkeit(id: string) {
    return this.stationsgeschwindigkeiten.value()?.find((g) => g.stationId === id) ?? null;
  }

  protected geschwindigkeit(ms: number | string): string {
    return geschwindigkeitText(ms, this.einheiten.einheit(), this.transloco.getActiveLang());
  }

  protected async fliessSpeichern(): Promise<void> {
    await this.fliessSetzen(nachMs(Number(this.fliessKmh), this.einheiten.einheit()), null);
  }

  private async fliessSetzen(ms: number, quelle: string | null): Promise<void> {
    if (
      await this.aktion.ausfuehren('lage.gespeichert', () =>
        this.api.invoke(fliessgeschwindigkeitSetzen, {
          ...this.params()!,
          body: { meterProSekunde: ms, quelle },
        }),
      )
    ) {
      this.fenster.set(null);
      this.bild.reload();
      this.fliessVorhersage.reload();
    }
  }

  protected async sperrenUmschalten(an: boolean): Promise<void> {
    if (
      await this.aktion.ausfuehren(null, () =>
        this.api.invoke(flusssperrenSetzen, {
          ...this.params()!,
          body: { an, standortId: null, aus: null },
        }),
      )
    ) {
      this.bild.reload();
    }
  }

  protected async sperreUmschalten(id: string): Promise<void> {
    if (
      await this.aktion.ausfuehren(null, () =>
        this.api.invoke(flusssperrenSetzen, {
          ...this.params()!,
          body: { an: null, standortId: id, aus: !this.sperreAus(id) },
        }),
      )
    ) {
      this.bild.reload();
    }
  }

  protected markierungStarten(): void {
    this.modusStart({ art: 'markierung', punkte: [] });
  }

  protected punktZurueck(): void {
    const m = this.modus();
    if (m?.art === 'markierung') {
      this.modus.set({ art: 'markierung', punkte: m.punkte.slice(0, -1) });
      this.entwurfZeichnen();
    }
  }

  protected async markierungSpeichern(punkte: LL[]): Promise<void> {
    const body = {
      form: this.form,
      name: this.markierungName.trim() || null,
      farbe: this.markierungFarbe,
      symbol: this.form === 'Punkt' ? this.markierungSymbol : null,
      punkte: punkte.map((p) => [p.lat, p.lon]),
    };
    const ok = await this.aktion.ausfuehren('lage.gespeichert', () =>
      this.api.invoke(markierungSetzen, { ...this.params()!, body }),
    );
    this.modusEnde();
    if (ok) {
      this.markierungName = '';
      this.bild.reload();
    }
  }

  protected async markierungLoeschen(markierungId: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('lage.gespeichert', () =>
        this.api.invoke(markierungEntfernen, { ...this.params()!, markierungId }),
      )
    ) {
      this.fenster.set(null);
      this.bild.reload();
    }
  }

  /** Objekt am Gewässer mit den Vorgaben seiner Objektart als festen Standort übernehmen (MB-16). */
  protected async objektUebernehmen(o: ObjektDto): Promise<void> {
    if (
      await this.aktion.ausfuehren('lage.objekt_uebernommen', () =>
        this.api.invoke(standortUebernehmen, {
          mandant: this.kontext.kennung(),
          body: { objekte: [o], standort: null },
        }),
      )
    ) {
      this.fenster.set(null);
      this.fest.reload();
    }
  }

  protected async streckeMarkieren(
    abschnitte: string[],
    abgesucht: boolean,
    laenge: number,
  ): Promise<void> {
    if (
      await this.aktion.ausfuehren('lage.gespeichert', () =>
        this.api.invoke(abschnitteMarkieren, {
          ...this.params()!,
          body: { abschnitte, abgesucht, laengeMeter: laenge },
        }),
      )
    ) {
      this.fenster.set(null);
      this.bild.reload();
    }
  }

  protected distanzStarten(): void {
    this.distanzErgebnis.set(null);
    const k = this.karte();
    if (k) {
      this.distanzEbene ??= L.layerGroup().addTo(k);
      this.distanzEbene.clearLayers();
    }
    this.modusStart({ art: 'distanz', a: null });
  }

  /** Flussdistanz (FD-01): Gewässernetz um beide Punkte, zuerst flussabwärts, sonst flussaufwärts. */
  private async distanzRechnen(a: LL, b: LL): Promise<void> {
    this.modus.set(null);
    this.element().nativeElement.style.cursor = '';
    this.fenster.set('distanz');
    const luft = distanz(a, b);
    this.distanzEbene?.addLayer(
      L.circleMarker([b.lat, b.lon], {
        radius: 7,
        color: '#111',
        fillColor: '#fff',
        fillOpacity: 1,
      }),
    );
    const rand = Math.max(1500, luft * 0.3);
    const la = rand / 111_320;
    const lo = rand / (111_320 * Math.cos((a.lat * Math.PI) / 180));
    try {
      const netz = await this.netze.rechteck(
        Math.min(a.lat, b.lat) - la,
        Math.min(a.lon, b.lon) - lo,
        Math.max(a.lat, b.lat) + la,
        Math.max(a.lon, b.lon) + lo,
      );
      const g = graph(netz);
      const A = fangen(g, a);
      const B = fangen(g, b);
      if (!A || !B || A.e > 300 || B.e > 300) {
        this.distanzErgebnis.set({
          luft,
          fluss: null,
          abwaerts: true,
          fehler: 'lage.nicht_am_gewaesser',
          zeiten: [],
        });
        return;
      }
      const ab = flussweg(g, A, B, true);
      const w = ab ?? flussweg(g, A, B, false);
      if (!w) {
        this.distanzErgebnis.set({ luft, fluss: null, abwaerts: true, zeiten: [] });
        return;
      }
      this.distanzEbene?.addLayer(
        L.polyline(
          w.pts.map((p) => [p.lat, p.lon]),
          { color: '#111', weight: 4, dashArray: '8 6' },
        ),
      );
      const f = this.fliess();
      const vergleich = (this.bild.value()?.einstellungen.vergleichsgeschwindigkeiten ?? []).map(
        Number,
      );
      const zeiten = [
        ...(f ? [{ kmh: f * 3.6, s: w.d / f, aktuell: true }] : []),
        ...vergleich
          .filter((v) => v > 0)
          .map((kmh) => ({ kmh, s: w.d / (kmh / 3.6), aktuell: false })),
      ];
      this.distanzErgebnis.set({
        luft,
        fluss: w.d,
        abwaerts: !!ab,
        zeiten,
        warnungen: this.standorteAmWeg(w.pts),
      });
    } catch (f) {
      this.distanzErgebnis.set({
        luft,
        fluss: null,
        abwaerts: true,
        fehler: schluessel(f),
        zeiten: [],
      });
    }
  }

  /** Feste Standorte mit Wirkung «Warnung» oder «begrenzt Suchgebiet», die der Weg passiert (WZ-04). */
  private standorteAmWeg(weg: LL[]): { name: string; sperre: boolean }[] {
    const f = this.fest.value();
    if (!f || weg.length < 2) {
      return [];
    }
    const wirkung = new Map(f.eigenschaften.map((e) => [e.id, e.wirkung]));
    const aus: { name: string; sperre: boolean }[] = [];
    for (const s of f.standorte) {
      const w = s.eigenschaften.map((e) => wirkung.get(e));
      const sperre = w.includes('Sperre');
      if (!s.aktiv || (!sperre && !w.includes('Warnung'))) {
        continue;
      }
      const punkte = s.punkte.length
        ? s.punkte.map((p) => ({ lat: Number(p[0]), lon: Number(p[1]) }))
        : [{ lat: Number(s.breite), lon: Number(s.laenge) }];
      if (punkte.some((p) => weg.some((q) => distanz(p, q) < 60))) {
        aus.push({ name: s.name, sperre });
      }
    }
    return aus;
  }

  /** Positionen, für die die ETA das Gewässernetz weiter laden soll (Markierungen, Externe, feste Standorte im Umkreis). */
  private weitePunkte(): (LL & { max?: number })[] {
    const b = this.bild.value();
    const l = this.lage.value();
    const aus: (LL & { max?: number })[] = [];
    b?.markierungen.forEach((m) =>
      m.punkte.forEach((p) => aus.push({ lat: Number(p[0]), lon: Number(p[1]) })),
    );
    l?.externe.forEach((x) => {
      if (x.breite != null && x.laenge != null) {
        aus.push({ lat: Number(x.breite), lon: Number(x.laenge) });
      }
    });
    const nahe = Number(b?.einstellungen.standortNaeheKm ?? 10) * 1000;
    untracked(() => this.fest.value())?.standorte.forEach((f) =>
      aus.push({ lat: Number(f.breite), lon: Number(f.laenge), max: nahe }),
    );
    return aus;
  }
}
