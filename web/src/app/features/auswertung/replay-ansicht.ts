import { DatePipe } from '@angular/common';
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  resource,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import * as L from 'leaflet';
import { Api } from '../../core/api/generiert/api';
import { meinReplayAbfragen } from '../../core/api/generiert/fn/einsatz/mein-replay-abfragen';
import { replayAbfragen } from '../../core/api/generiert/fn/einsatz/replay-abfragen';
import { lageeinstellungenAbfragen } from '../../core/api/generiert/fn/lage/lageeinstellungen-abfragen';
import { EinsatzlogDto } from '../../core/api/generiert/models/einsatzlog-dto';
import { ReplayDto } from '../../core/api/generiert/models/replay-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Meldung } from '../../shared/meldung/meldung';
import { logWerte } from '../einsatz/einsatz';
import { esc, farbeOk, grundkarte } from '../lage/grundkarte';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import {
  abdeckung,
  personenzustand,
  Personenzustand,
  position,
  RASTER,
  sichtbarBei,
  spur,
  Spurpunkt,
  SPURLAENGEN,
  TEMPI,
  uhrzeit,
  Zeitraum,
  zeitraeume,
} from './replay';

/** Ein- und ausblendbare Inhalte der Karte. */
const KATEGORIEN = [
  'personen',
  'rettlinge',
  'helikopter',
  'markierungen',
  'nachrichten',
  'pls',
  'abdeckung',
] as const;
type Kategorie = (typeof KATEGORIEN)[number];

/** Spur mit Punkten als Zahlen, Farbe und Gruppe (Spezialrolle bzw. Art). */
interface Replayspur {
  schluessel: string;
  art: string;
  name: string;
  farbe: string;
  gruppe: string;
  punkte: Spurpunkt[];
}

const SPUR_KEY = 'sw_rptrail';
const ANSICHT_KEY = 'sw_rpview';
const GROESSE_KEY = 'sw_rpsize';

const lesen = (k: string): string | null => globalThis.localStorage?.getItem(k) ?? null;
const schreiben = (k: string, v: string) => globalThis.localStorage?.setItem(k, v);

/**
 * Replay eines aufgezeichneten Einsatzes (AR-04): Karte mit Zeitregler, Abspielen in mehreren Tempi, Spuren
 * mit wählbarer Länge, Personen nach Spezialrolle, Folgen, Ansicht und Einsatzlog bis zum gewählten Zeitpunkt.
 */
@Component({
  selector: 'sw-replay-ansicht',
  imports: [TranslocoDirective, FormsModule, DatePipe, RouterLink, Meldung],
  host: { '(document:keydown)': 'taste($event)' },
  template: `
    <section *transloco="let t" class="replay">
      <p>
        <a routerLink=".." data-test="replay-zurueck"
          >← {{ t(meine() ? 'meine_einsaetze.titel' : 'aufzeichnung.verwaltung') }}</a
        >
      </p>
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (daten.value(); as d) {
        <h2>
          <span translate="no">{{ d.einsatz.meldung }}</span>
          <small>{{ d.beginn | date: 'dd.MM.yyyy HH:mm' }}</small>
        </h2>
      }
      <div class="flaeche">
        <div class="kartenbereich">
          <div #karte class="karte" data-test="replay-karte"></div>
          @if (pausiert()) {
            <div class="pause-hinweis" data-test="replay-pause">
              {{ t('aufzeichnung.pause_hinweis') }}
            </div>
          }
        </div>
        <aside class="seite">
          <h3>{{ t('aufzeichnung.personen') }}</h3>
          @for (g of gruppen(); track g.name) {
            <div class="gruppe">
              <strong translate="no">{{ g.name || t('aufzeichnung.ohne_rolle') }}</strong>
              @for (s of g.spuren; track s.schluessel) {
                <button
                  type="button"
                  class="person"
                  [class.aktiv]="folgen() === s.schluessel"
                  (click)="folgenUm(s.schluessel)"
                  data-test="replay-person"
                >
                  <span class="punkt" [style.background]="s.farbe"></span>
                  <span translate="no">{{ s.name }}</span>
                  @if (zustand().get(s.name); as z) {
                    @if (z.notruf) {
                      <span class="sos" data-test="replay-sos">{{ t('aufzeichnung.notruf') }}</span>
                    }
                    @if (z.status) {
                      <small class="status" translate="no" data-test="replay-status">{{
                        z.status
                      }}</small>
                    }
                  }
                  @if (folgen() === s.schluessel) {
                    <span aria-hidden="true">✕</span>
                  }
                </button>
              }
            </div>
          } @empty {
            <p class="hinweis">{{ t('aufzeichnung.keine_personen') }}</p>
          }
          <h3>{{ t('aufzeichnung.log') }}</h3>
          <ol class="log" data-test="replay-log">
            @for (z of logBis(); track z.id) {
              <li>
                <button type="button" class="link" (click)="springen(z.zeit)">
                  {{ z.zeit | date: 'HH:mm:ss' }}
                </button>
                <span translate="no">{{ z.person }}</span>
                {{ t('einsatzlog.' + z.art, werte(z)) }}
              </li>
            }
          </ol>
        </aside>
      </div>

      <div class="steuerung">
        <button type="button" (click)="umschalten()" data-test="replay-abspielen">
          {{ t(spielt() ? 'aufzeichnung.anhalten' : 'aufzeichnung.abspielen') }}
        </button>
        <span class="zeit" data-test="replay-zeit">{{ zeitText() }}</span>
        <div class="regler">
          <div class="balken" aria-hidden="true">
            @for (z of raeume(); track $index) {
              <span
                [style.left.%]="(z.von / dauer()) * 100"
                [style.width.%]="((z.bis - z.von) / dauer()) * 100"
              ></span>
            }
          </div>
          <input
            type="range"
            min="0"
            [max]="dauer()"
            step="1"
            [ngModel]="zeit()"
            (ngModelChange)="zeit.set(+$event)"
            [attr.aria-label]="t('aufzeichnung.zeitpunkt')"
            data-test="replay-regler"
          />
        </div>
        <label>
          {{ t('aufzeichnung.tempo') }}
          <select [ngModel]="tempo()" (ngModelChange)="tempo.set(+$event)" data-test="replay-tempo">
            @for (x of tempi; track x) {
              <option [ngValue]="x">{{ x }}×</option>
            }
          </select>
        </label>
        <label>
          {{ t('aufzeichnung.spurlaenge') }}
          <select [ngModel]="spurlaenge()" (ngModelChange)="spurlaengeSetzen($event)">
            @for (x of spurlaengen; track $index) {
              <option [ngValue]="x">
                {{
                  x === null
                    ? t('aufzeichnung.spur_ganz')
                    : x === 0
                      ? t('aufzeichnung.spur_keine')
                      : t('aufzeichnung.spur_min', { n: x })
                }}
              </option>
            }
          </select>
        </label>
        <button
          type="button"
          (click)="ansichtOffen.set(!ansichtOffen())"
          data-test="replay-ansicht"
        >
          {{ t('aufzeichnung.ansicht') }}
        </button>
        <label>
          <input type="checkbox" [ngModel]="auto()" (ngModelChange)="auto.set($event)" />
          {{ t('aufzeichnung.auto') }}
        </label>
      </div>
      @if (ansichtOffen()) {
        <div class="ansicht" data-test="replay-ansicht-feld">
          @for (k of kategorien; track k) {
            <label>
              <input type="checkbox" [checked]="ansicht().has(k)" (change)="kategorie(k)" />
              {{ t('aufzeichnung.zeige_' + k) }}
            </label>
          }
          <label>
            {{ t('aufzeichnung.groesse') }} {{ groesse() }} %
            <input
              type="range"
              min="50"
              max="250"
              step="10"
              [ngModel]="groesse()"
              (ngModelChange)="groesseSetzen(+$event)"
            />
          </label>
        </div>
      }
    </section>
  `,
  styles: `
    .flaeche {
      display: grid;
      grid-template-columns: 1fr 18rem;
      gap: 0.75rem;
    }
    @media (max-width: 50rem) {
      .flaeche {
        grid-template-columns: 1fr;
      }
    }
    .kartenbereich {
      position: relative;
    }
    .karte {
      height: 32rem;
      border-radius: 0.5rem;
    }
    .pause-hinweis {
      position: absolute;
      top: 0.5rem;
      left: 50%;
      transform: translateX(-50%);
      z-index: 500;
      background: #475569;
      color: #fff;
      padding: 0.2rem 0.6rem;
      border-radius: 1rem;
    }
    .seite {
      max-height: 32rem;
      overflow: auto;
    }
    .person {
      display: flex;
      gap: 0.4rem;
      align-items: center;
      width: 100%;
      text-align: left;
    }
    .person .sos {
      background: #dc2626;
      color: #fff;
      border-radius: 3px;
      padding: 0 0.3rem;
      font-size: 0.75rem;
    }
    .person .status {
      opacity: 0.75;
    }
    .person.aktiv {
      font-weight: bold;
    }
    .punkt {
      display: inline-block;
      width: 0.7rem;
      height: 0.7rem;
      border-radius: 50%;
    }
    .log {
      list-style: none;
      padding: 0;
      font-size: 0.85rem;
    }
    .steuerung,
    .ansicht {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      align-items: center;
      margin-top: 0.75rem;
    }
    .regler {
      position: relative;
      flex: 1 1 16rem;
    }
    .regler input {
      width: 100%;
    }
    .balken {
      position: relative;
      height: 0.3rem;
      background: #cbd5e1;
    }
    .balken span {
      position: absolute;
      top: 0;
      height: 100%;
      background: #dc2626;
    }
    .zeit {
      font-variant-numeric: tabular-nums;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReplayAnsicht {
  readonly id = input.required<string>();
  /** Unter «Meine Einsätze» (LO-04): eigener Einsatz, je nach Einstellung anonym. */
  readonly meine = input(false);
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  private readonly element = viewChild.required<ElementRef<HTMLElement>>('karte');
  private readonly karte = signal<L.Map | null>(null);
  private readonly ebene = L.layerGroup();
  private grund: L.Layer | null = null;
  private eingepasst = false;
  private bild = 0;
  private letztesBild = 0;

  protected readonly fehler = fehlerSchluessel;
  protected readonly kategorien = KATEGORIEN;
  protected readonly tempi = TEMPI;
  protected readonly spurlaengen = SPURLAENGEN;

  protected readonly zeit = signal(0);
  protected readonly spielt = signal(false);
  protected readonly tempo = signal<number>(10);
  protected readonly spurlaenge = signal<number | null>(ReplayAnsicht.spurlaengeLesen());
  protected readonly ansicht = signal<Set<Kategorie>>(ReplayAnsicht.ansichtLesen());
  protected readonly groesse = signal(
    Math.min(250, Math.max(50, +(lesen(GROESSE_KEY) ?? 100) || 100)),
  );
  protected readonly ansichtOffen = signal(false);
  protected readonly auto = signal(true);
  protected readonly folgen = signal<string | null>(null);

  protected readonly daten = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      return mandant ? { mandant, id: this.id(), meine: this.meine() } : undefined;
    },
    loader: ({ params: { meine, ...p } }) =>
      this.api.invoke(meine ? meinReplayAbfragen : replayAbfragen, p),
  });
  private readonly einstellungen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(lageeinstellungenAbfragen, { mandant }),
  });

  protected readonly dauer = computed(() => {
    const d = this.daten.value();
    return d ? Math.max(1, Math.round((Date.parse(d.ende) - Date.parse(d.beginn)) / 1000)) : 1;
  });
  protected readonly raeume = computed<Zeitraum[]>(() => {
    const d = this.daten.value();
    return d ? zeitraeume(d.abschnitte, d.beginn, d.ende) : [];
  });
  protected readonly spuren = computed<Replayspur[]>(() => {
    const d = this.daten.value();
    return d ? ReplayAnsicht.spurenAus(d) : [];
  });
  protected readonly gruppen = computed(() => {
    const d = this.daten.value();
    const personen = this.spuren().filter((s) => s.art === 'Person');
    const reihenfolge = (d?.rollen ?? []).map((r) => r.name);
    const namen = [...new Set(personen.map((s) => s.gruppe))].sort(
      (a, b) => ReplayAnsicht.rang(reihenfolge, a) - ReplayAnsicht.rang(reihenfolge, b),
    );
    return namen.map((name) => ({ name, spuren: personen.filter((s) => s.gruppe === name) }));
  });
  protected readonly pausiert = computed(() => {
    const t = this.zeit();
    return this.raeume().length > 0 && !this.raeume().some((z) => t >= z.von && t <= z.bis);
  });
  protected readonly zeitText = computed(() => {
    const d = this.daten.value();
    return d ? uhrzeit(d.beginn, this.zeit()) : '';
  });
  /** Status und laufende Notrufe je Person zum gewählten Zeitpunkt (ST-11, SO-05). */
  protected readonly zustand = computed(() => {
    const d = this.daten.value();
    return d ? personenzustand(d.log, d.beginn, this.zeit()) : new Map<string, Personenzustand>();
  });
  protected readonly logBis = computed(() => {
    const d = this.daten.value();
    if (!d) {
      return [];
    }
    const grenze = Date.parse(d.beginn) + this.zeit() * 1000;
    return d.log.filter((z) => Date.parse(z.zeit) <= grenze).reverse();
  });

  constructor() {
    afterNextRender(() => {
      const m = L.map(this.element().nativeElement).setView([46.8, 8.2], 8);
      L.control.scale({ imperial: false }).addTo(m);
      this.ebene.addTo(m);
      m.on('dragstart', () => this.folgen.set(null));
      this.karte.set(m);
    });
    effect(() => {
      const m = this.karte();
      const e = this.einstellungen.value();
      if (!m || !e?.karten.length || this.grund) {
        return;
      }
      const k = e.karten.find((x) => x.schluessel === e.standardKarte) ?? e.karten[0];
      this.grund = grundkarte(k).addTo(m);
    });
    effect(() => {
      const m = this.karte();
      const d = this.daten.value();
      if (!m || !d) {
        return;
      }
      this.zeichnen(m, d, this.zeit());
    });
    inject(DestroyRef).onDestroy(() => {
      cancelAnimationFrame(this.bild);
      this.karte()?.remove();
    });
  }

  protected werte(z: EinsatzlogDto): Record<string, string> {
    return logWerte(z, (k) => this.transloco.translate(k));
  }

  /** Leertaste startet und hält an, ausser in Eingabefeldern. */
  protected taste(e: KeyboardEvent): void {
    const ziel = e.target as HTMLElement | null;
    if (e.code !== 'Space' || ziel?.closest('input, select, textarea, button')) {
      return;
    }
    e.preventDefault();
    this.umschalten();
  }

  protected umschalten(): void {
    if (this.spielt()) {
      this.spielt.set(false);
      cancelAnimationFrame(this.bild);
      return;
    }
    if (this.zeit() >= this.dauer()) {
      this.zeit.set(0);
    }
    this.spielt.set(true);
    this.letztesBild = performance.now();
    this.bild = requestAnimationFrame((j) => this.schritt(j));
  }

  private schritt(jetzt: number): void {
    if (!this.spielt()) {
      return;
    }
    const dt = (jetzt - this.letztesBild) / 1000;
    this.letztesBild = jetzt;
    const t = Math.min(this.dauer(), this.zeit() + dt * this.tempo());
    this.zeit.set(t);
    if (t >= this.dauer()) {
      this.spielt.set(false);
      return;
    }
    this.bild = requestAnimationFrame((j) => this.schritt(j));
  }

  protected springen(zeit: string): void {
    const d = this.daten.value();
    if (d) {
      this.zeit.set(
        Math.max(0, Math.min(this.dauer(), (Date.parse(zeit) - Date.parse(d.beginn)) / 1000)),
      );
    }
  }

  protected folgenUm(schluessel: string): void {
    this.folgen.set(this.folgen() === schluessel ? null : schluessel);
    const d = this.daten.value();
    const m = this.karte();
    const s = this.spuren().find((x) => x.schluessel === schluessel);
    const p = s && position(s.punkte, this.zeit(), this.raeume());
    if (m && d && p) {
      m.panTo(p);
    }
  }

  protected spurlaengeSetzen(x: number | null): void {
    this.spurlaenge.set(x);
    schreiben(SPUR_KEY, x === null ? 'alle' : String(x));
  }

  protected kategorie(k: Kategorie): void {
    const neu = new Set(this.ansicht());
    if (!neu.delete(k)) {
      neu.add(k);
    }
    this.ansicht.set(neu);
    schreiben(ANSICHT_KEY, [...neu].join(','));
  }

  protected groesseSetzen(x: number): void {
    this.groesse.set(x);
    schreiben(GROESSE_KEY, String(x));
  }

  private zeichnen(m: L.Map, d: ReplayDto, t: number): void {
    this.ebene.clearLayers();
    const zeige = untracked(this.ansicht);
    const raeume = this.raeume();
    const laenge = untracked(this.spurlaenge);
    const radius = (7 * untracked(this.groesse)) / 100;
    const folgen = untracked(this.folgen);
    const zustand = personenzustand(d.log, d.beginn, t);
    const sichtbar: L.LatLng[] = [];
    for (const s of this.spuren()) {
      const kat: Kategorie =
        s.art === 'Person' ? 'personen' : s.art === 'Rettling' ? 'rettlinge' : 'helikopter';
      if (!zeige.has(kat)) {
        continue;
      }
      for (const teil of spur(s.punkte, t, raeume, laenge)) {
        L.polyline(teil, { color: s.farbe, weight: 3, opacity: 0.6 }).addTo(this.ebene);
      }
      const p = position(s.punkte, t, raeume);
      if (p) {
        sichtbar.push(L.latLng(p[0], p[1]));
        const z = s.art === 'Person' ? zustand.get(s.name) : undefined;
        if (z?.notruf) {
          L.circleMarker(p, { radius: radius * 2, color: '#dc2626', weight: 3, fill: false }).addTo(
            this.ebene,
          );
        }
        const titel = [z?.notruf ? 'SOS' : '', esc(s.name), z?.status ? esc(z.status) : '']
          .filter((x) => x)
          .join(' · ');
        L.circleMarker(p, {
          radius: s.art === 'Helikopter' ? radius * 1.3 : radius,
          color: z?.notruf ? '#dc2626' : '#fff',
          weight: 2,
          fillColor: s.farbe,
          fillOpacity: 1,
        })
          .bindTooltip(titel)
          .addTo(this.ebene);
        if (folgen === s.schluessel) {
          m.panTo(p, { animate: false });
        }
      }
    }
    if (zeige.has('abdeckung')) {
      const g = 10 ** -RASTER;
      const personen = this.spuren()
        .filter((s) => s.art === 'Person')
        .map((s) => s.punkte);
      for (const [b, l] of abdeckung(personen, t, raeume)) {
        L.rectangle(
          [
            [b, l],
            [b + g, l + g],
          ],
          { stroke: false, fillColor: '#16a34a', fillOpacity: 0.35, interactive: false },
        ).addTo(this.ebene);
      }
    }
    if (zeige.has('markierungen')) {
      for (const mk of d.markierungen) {
        if (!sichtbarBei(t, d.beginn, mk.erstellt, mk.entfernt)) {
          continue;
        }
        const pts = mk.punkte.map((p) => L.latLng(Number(p[0]), Number(p[1])));
        const farbe = farbeOk(mk.farbe);
        const name = esc(mk.name);
        if (mk.form === 'Bereich' && pts.length >= 3) {
          L.polygon(pts, { color: farbe, weight: 2, fillOpacity: 0.15 })
            .bindTooltip(name)
            .addTo(this.ebene);
        } else if (mk.form === 'Linie' && pts.length >= 2) {
          L.polyline(pts, { color: farbe, weight: 3 }).bindTooltip(name).addTo(this.ebene);
        } else if (pts.length) {
          L.circleMarker(pts[0], { radius: 6, color: farbe, fillOpacity: 0.7 })
            .bindTooltip(name)
            .addTo(this.ebene);
        }
      }
    }
    if (zeige.has('nachrichten')) {
      for (const n of d.nachrichten) {
        if (n.breite === null || n.laenge === null || !sichtbarBei(t, d.beginn, n.zeit)) {
          continue;
        }
        L.marker([Number(n.breite), Number(n.laenge)], {
          icon: L.divIcon({ className: 'replay-nachricht', html: '✉', iconSize: [20, 20] }),
        })
          .bindTooltip(`${esc(n.name)}: ${esc(n.text)}`)
          .addTo(this.ebene);
      }
    }
    if (zeige.has('pls')) {
      for (const p of d.pls) {
        if (p.zeit && !sichtbarBei(t, d.beginn, p.zeit)) {
          continue;
        }
        L.marker([Number(p.breite), Number(p.laenge)], {
          icon: L.divIcon({ className: 'replay-pls', html: 'PLS', iconSize: [32, 18] }),
        }).addTo(this.ebene);
      }
    }
    if (!this.eingepasst || (untracked(this.auto) && !folgen && untracked(this.spielt))) {
      const alle = sichtbar.length ? sichtbar : this.alleOrte(d);
      if (alle.length) {
        const rahmen = L.latLngBounds(alle);
        if (!this.eingepasst || !m.getBounds().pad(-0.1).contains(rahmen)) {
          m.fitBounds(rahmen.pad(0.2), { maxZoom: 17, animate: false });
        }
        this.eingepasst = true;
      }
    }
  }

  /** Alle Orte der Aufzeichnung für den ersten Ausschnitt. */
  private alleOrte(d: ReplayDto): L.LatLng[] {
    const orte = this.spuren().flatMap((s) => s.punkte.map((p) => L.latLng(p[1], p[2])));
    for (const p of d.pls) {
      orte.push(L.latLng(Number(p.breite), Number(p.laenge)));
    }
    return orte;
  }

  private static spurenAus(d: ReplayDto): Replayspur[] {
    const rollen = new Map(d.rollen.map((r) => [r.id, r]));
    return d.spuren.map((s) => {
      const rolle = s.spezialrolleId ? rollen.get(s.spezialrolleId) : undefined;
      const farbe =
        s.art === 'Rettling'
          ? '#dc2626'
          : s.art === 'Helikopter'
            ? '#7c3aed'
            : s.art === 'Fahrzeug'
              ? '#0d9488'
              : rolle
                ? farbeOk(rolle.farbe)
                : '#2563eb';
      return {
        schluessel: s.art + ':' + s.bezug,
        art: s.art,
        name: s.name,
        farbe,
        gruppe: rolle?.name ?? '',
        punkte: s.punkte.map((p) => p.map(Number)),
      };
    });
  }

  private static rang(reihenfolge: string[], name: string): number {
    const i = reihenfolge.indexOf(name);
    return i < 0 ? reihenfolge.length : i;
  }

  private static spurlaengeLesen(): number | null {
    const w = lesen(SPUR_KEY);
    if (w === null) {
      return 15;
    }
    if (w === 'alle') {
      return null;
    }
    const n = +w;
    return SPURLAENGEN.includes(n) ? n : 15;
  }

  private static ansichtLesen(): Set<Kategorie> {
    const w = lesen(ANSICHT_KEY);
    if (w === null) {
      return new Set(KATEGORIEN.filter((k) => k !== 'abdeckung'));
    }
    return new Set(
      w.split(',').filter((k): k is Kategorie => (KATEGORIEN as readonly string[]).includes(k)),
    );
  }
}
