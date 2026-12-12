import { alsEinheit, geschwindigkeitText } from '../../core/einheiten/einheiten';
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
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import * as L from 'leaflet';
import { Api } from '../../core/api/generiert/api';
import { oeffentlicheAnsichtAbfragen } from '../../core/api/generiert/fn/oeffentlich/oeffentliche-ansicht-abfragen';
import { oeffentlichesGewaessernetzAbfragen } from '../../core/api/generiert/fn/oeffentlich/oeffentliches-gewaessernetz-abfragen';
import { oeffentlichesLagebildAbfragen } from '../../core/api/generiert/fn/oeffentlich/oeffentliches-lagebild-abfragen';
import { EinsatzlogDto } from '../../core/api/generiert/models/einsatzlog-dto';
import { OeffentlicheSperreDto } from '../../core/api/generiert/models/oeffentliche-sperre-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Meldung } from '../../shared/meldung/meldung';
import { Sprachwahl } from '../../shared/sprachwahl/sprachwahl';
import { logWerte } from '../einsatz/einsatz';
import { Sperre, Suchgebiet, netzWunsch, suchgebiet } from '../lage/geo';
import { Gewaessernetze } from '../lage/gewaessernetze';
import { esc, farbeOk, grundkarte } from '../lage/grundkarte';
import { posten, quellen, rettlingName } from '../lage/quellen';

/** Abfrage der öffentlichen Ansicht; ohne Echtzeitkanal (keine Anmeldung). */
const INTERVALL_MS = 5000;
const GEBIET = '#ff4d2e';
/** Ebenen der öffentlichen Karte, Namen wie in der Einsatz-App. */
const EBENEN = ['gebiet', 'markierungen', 'personen'] as const;
type Ebene = (typeof EBENEN)[number];
const sek = (iso: string) => Math.floor(Date.parse(iso) / 1000);

/** Flusssperren der öffentlichen Ansicht (ohne Namen) für das Suchgebiet. */
export function oeffentlicheSperren(s: readonly OeffentlicheSperreDto[]): Sperre[] {
  return s.map((x) => ({
    lat: Number(x.breite),
    lon: Number(x.laenge),
    name: '',
    punkte: x.form === 'Punkt' ? undefined : x.punkte.map((p) => p.map(Number)),
    linie: x.form === 'Linie',
  }));
}

/**
 * Öffentliche Ansicht eines Einsatzes (OE-01 bis OE-05): Karte mit Suchgebiet, Einsatzkräften, Rettlingen und
 * Markierungen, wahlweise ohne Namen und mit Einsatzlog. Ohne Anmeldung, der Token im Link ist der Zugang. Vor dem
 * Start einer vorbereiteten Übung eine Warteseite, nach dem Ende nur die Eckdaten.
 */
@Component({
  selector: 'sw-oeffentlich',
  imports: [TranslocoDirective, DatePipe, DecimalPipe, Meldung, Sprachwahl],
  providers: [Gewaessernetze],
  template: `
    <div *transloco="let t" class="rahmen">
      @let a = ansicht.value();
      @if (ansicht.error() && !a) {
        <main class="seite">
          <sw-sprachwahl />
          <sw-meldung>{{ t(fehler(ansicht.error())) }}</sw-meldung>
        </main>
      } @else if (a && a.zustand !== 'laeuft') {
        <main class="seite" data-test="oeffentlich-info">
          <sw-sprachwahl />
          <h1>{{ t('oeffentlich.titel') }}</h1>
          @if (a.zustand === 'wartet') {
            <p translate="no">
              <b>{{ a.titel }}</b>
            </p>
            <sw-meldung art="hinweis">{{ t('oeffentlich.wartet') }}</sw-meldung>
          } @else {
            <p>
              <b translate="no">{{ a.typname }}</b>
              @if (a.meldung) {
                · <span translate="no">{{ a.meldung }}</span>
              }
            </p>
            <p>
              {{ a.alarmzeit | date: 'dd.MM.yyyy HH:mm' }} –
              {{ a.beendet | date: 'dd.MM.yyyy HH:mm' }}
            </p>
            <sw-meldung art="hinweis">{{ t('oeffentlich.beendet') }}</sw-meldung>
          }
        </main>
      }
      <div
        class="karte"
        #karte
        [hidden]="a?.zustand !== 'laeuft'"
        [attr.aria-label]="t('oeffentlich.titel')"
      ></div>
      @if (a?.zustand === 'laeuft') {
        <header class="kopf">
          <span class="typ" [style.background]="typfarbe()" translate="no">{{ a?.typname }}</span>
          <b translate="no">{{ a?.meldung }}</b>
          @if (fliessText(); as f) {
            <small data-test="oeffentlich-fliess"> {{ t('lage.fliess') }}: {{ f }} </small>
          }
        </header>
        <div class="knoepfe">
          <button
            type="button"
            class="fab"
            data-test="oeffentlich-uebersicht"
            [class.aktiv]="uebersicht()"
            [attr.aria-pressed]="uebersicht()"
            [title]="t('oeffentlich.uebersicht')"
            (click)="uebersichtAn()"
          >
            ⤢
          </button>
          <button
            type="button"
            class="fab"
            data-test="oeffentlich-zentrieren"
            [title]="t('oeffentlich.zentrieren')"
            (click)="zentrieren()"
          >
            ◎
          </button>
          <button
            type="button"
            class="fab"
            data-test="oeffentlich-ansicht"
            [attr.aria-expanded]="fenster() === 'ansicht'"
            [title]="t('lage.fenster.ansicht')"
            (click)="umschalten('ansicht')"
          >
            🗺
          </button>
          @if (a?.log) {
            <button
              type="button"
              class="fab"
              data-test="oeffentlich-log-knopf"
              [attr.aria-expanded]="fenster() === 'log'"
              [title]="t('einsatz.log')"
              (click)="umschalten('log')"
            >
              ☰
            </button>
          }
          <sw-sprachwahl />
        </div>
        @if (fenster() === 'ansicht') {
          <aside class="fenster" role="dialog" [attr.aria-label]="t('lage.fenster.ansicht')">
            <header>
              <b>{{ t('lage.fenster.ansicht') }}</b>
              <button type="button" (click)="fenster.set(null)">
                {{ t('allgemein.schliessen') }}
              </button>
            </header>
            <label>
              {{ t('lage.grundkarte') }}
              <select
                data-test="oeffentlich-grundkarte"
                [value]="karteGewaehlt() ?? ''"
                (change)="karteGewaehlt.set($any($event.target).value)"
              >
                @for (
                  k of bild.value()?.lagebild?.einstellungen?.karten ?? [];
                  track k.schluessel
                ) {
                  <option [value]="k.schluessel" [selected]="k.schluessel === karteGewaehlt()">
                    {{ k.name }}
                  </option>
                }
              </select>
            </label>
            @for (e of EBENEN; track e) {
              <label class="zeile">
                <input
                  type="checkbox"
                  [checked]="sichtbar().has(e)"
                  (change)="ebeneUmschalten(e)"
                />
                {{ t('lage.ebene.' + e) }}
              </label>
            }
          </aside>
        }
        @if (fenster() === 'log' && a?.log; as log) {
          <aside class="fenster" role="dialog" [attr.aria-label]="t('einsatz.log')">
            <header>
              <b>{{ t('einsatz.log') }}</b>
              <button type="button" (click)="fenster.set(null)">
                {{ t('allgemein.schliessen') }}
              </button>
            </header>
            <ul data-test="oeffentlich-log">
              @for (z of log; track z.id) {
                <li>
                  <small class="hinweis">{{ z.zeit | date: 'dd.MM. HH:mm' }}</small>
                  <span translate="no">{{ z.person }}</span>
                  {{ t('einsatzlog.' + z.art, werte(z)) }}
                </li>
              }
            </ul>
          </aside>
        }
      }
    </div>
  `,
  styles: `
    :host,
    .rahmen {
      display: block;
    }
    .karte {
      position: fixed;
      inset: 0;
      background: #dfe6ee;
    }
    .karte[hidden] {
      display: none;
    }
    .kopf {
      position: fixed;
      top: max(0.6rem, env(safe-area-inset-top));
      left: 50%;
      transform: translateX(-50%);
      z-index: 1000;
      display: flex;
      gap: 0.5rem;
      align-items: center;
      max-width: calc(100% - 9rem);
      padding: 0.35rem 0.7rem;
      border-radius: 0.6rem;
      background: var(--bg, #fff);
      box-shadow: 0 1px 6px #0003;
    }
    .typ {
      padding: 0.1rem 0.45rem;
      border-radius: 0.4rem;
      color: #fff;
    }
    .knoepfe {
      position: fixed;
      top: max(0.6rem, env(safe-area-inset-top));
      left: 0.6rem;
      z-index: 1000;
      display: flex;
      gap: 0.4rem;
      align-items: center;
    }
    .fab {
      min-width: 2.75rem;
      min-height: 2.75rem;
      border-radius: 0.6rem;
      border: 1px solid var(--line, #999);
      background: var(--bg, #fff);
      font-size: 1.2rem;
    }
    .fab.aktiv {
      border-color: ${GEBIET};
    }
    .fenster {
      position: fixed;
      top: 0;
      right: 0;
      bottom: 0;
      z-index: 1002;
      width: min(26rem, 100%);
      overflow-y: auto;
      padding: 0.6rem 0.8rem calc(0.8rem + env(safe-area-inset-bottom));
      background: var(--bg, #fff);
      box-shadow: -2px 0 10px #0004;
    }
    .fenster header {
      display: flex;
      justify-content: space-between;
      align-items: center;
    }
    .fenster label {
      display: grid;
      gap: 0.2rem;
      margin: 0.4rem 0;
    }
    .fenster label.zeile {
      display: flex;
      gap: 0.5rem;
      align-items: center;
    }
    .fenster select {
      font-size: 16px;
    }
    .fenster ul {
      list-style: none;
      padding: 0;
    }
    .fenster li {
      padding: 0.25rem 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Oeffentlich {
  private readonly api = inject(Api);
  private readonly netze = inject(Gewaessernetze);
  private readonly transloco = inject(TranslocoService);
  readonly mandant = input.required<string>();
  readonly token = input.required<string>();
  protected readonly fehler = fehlerSchluessel;
  private readonly element = viewChild.required<ElementRef<HTMLElement>>('karte');
  private readonly karte = signal<L.Map | null>(null);
  private readonly ebenen = new Map<string, L.LayerGroup>();
  private grund: (L.Layer & { _schluessel?: string }) | null = null;
  private readonly jetzt = signal(Math.floor(Date.now() / 1000));
  /** Automatische Übersicht (OE-04): die Karte folgt allem Sichtbaren, bis jemand sie verschiebt. */
  protected readonly uebersicht = signal(true);
  protected readonly fenster = signal<'ansicht' | 'log' | null>(null);
  protected readonly EBENEN = EBENEN;
  protected readonly sichtbar = signal(new Set<Ebene>(EBENEN));
  protected readonly karteGewaehlt = signal<string | null>(null);
  private eigeneBewegung = false;

  protected readonly ansicht = resource({
    params: () => ({ mandant: this.mandant(), token: this.token() }),
    loader: ({ params }) => this.api.invoke(oeffentlicheAnsichtAbfragen, params),
  });
  protected readonly bild = resource({
    params: () =>
      this.ansicht.value()?.zustand === 'laeuft'
        ? { mandant: this.mandant(), token: this.token() }
        : undefined,
    loader: ({ params }) => this.api.invoke(oeffentlichesLagebildAbfragen, params),
  });

  /** Fliessgeschwindigkeit (gespeichert in m/s) in der Einheit der Organisation (KO-09). */
  protected readonly fliessText = computed(() => {
    const f = this.bild.value()?.lagebild.fliessgeschwindigkeit;
    const e = alsEinheit(this.ansicht.value()?.geschwindigkeit) ?? 'kmh';
    return f == null ? null : geschwindigkeitText(f, e, this.transloco.getActiveLang());
  });
  protected readonly typfarbe = computed(() => farbeOk(this.ansicht.value()?.typfarbe, '#2a7de1'));

  private readonly gebiet = computed<Suchgebiet | null>(() => {
    const l = this.ansicht.value()?.lage;
    const ob = this.bild.value();
    this.netze.version();
    const f = ob?.lagebild.fliessgeschwindigkeit;
    if (!l || !ob || f == null || !l.funktionen.includes('area')) {
      return null;
    }
    const b = ob.lagebild;
    const qs = quellen(l, b, this.text('lage.unbekannt'));
    if (!qs.length) {
      return null;
    }
    const ende = l.einsatz.beendet ? sek(l.einsatz.beendet) : this.jetzt();
    return suchgebiet(qs, Number(f), ende, posten(l), oeffentlicheSperren(ob.sperren), (q, drift) =>
      untracked(() => this.netze.stand(q, drift, netzWunsch(q, []))),
    );
  });

  constructor() {
    this.netze.abfrage = (p) =>
      this.api.invoke(oeffentlichesGewaessernetzAbfragen, {
        mandant: this.mandant(),
        token: this.token(),
        ...p,
      });
    afterNextRender(() => this.karteAnlegen());
    effect(() => this.grundkarteZeigen());
    effect(() => this.zeichnen());
    const takt = setInterval(() => {
      this.jetzt.set(Math.floor(Date.now() / 1000));
      if (!this.ansicht.isLoading()) {
        this.ansicht.reload();
      }
      if (this.bild.value() && !this.bild.isLoading()) {
        this.bild.reload();
      }
    }, INTERVALL_MS);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(takt);
      this.karte()?.remove();
    });
  }

  protected werte(z: EinsatzlogDto): Record<string, string> {
    return logWerte(z, (s) => this.text(s));
  }

  protected umschalten(f: 'ansicht' | 'log'): void {
    this.fenster.set(this.fenster() === f ? null : f);
  }

  protected ebeneUmschalten(e: Ebene): void {
    const s = new Set(this.sichtbar());
    const g = this.ebenen.get(e);
    const m = this.karte();
    if (s.has(e)) {
      s.delete(e);
      if (g && m) {
        m.removeLayer(g);
      }
    } else {
      s.add(e);
      g?.addTo(m!);
    }
    this.sichtbar.set(s);
  }

  /** Zentriert auf den PLS des Einsatzes, sonst auf den ersten PLS eines Rettlings. */
  protected zentrieren(): void {
    const b = this.bild.value()?.lagebild;
    const p = b?.pls ?? b?.rettlingPls[0];
    const m = this.karte();
    if (!p || !m) {
      return;
    }
    this.uebersicht.set(false);
    this.eigeneBewegung = true;
    m.setView([Number(p.breite), Number(p.laenge)], Math.max(m.getZoom(), 14), { animate: false });
    this.eigeneBewegung = false;
  }

  protected uebersichtAn(): void {
    this.uebersicht.set(true);
    this.einpassen(true);
  }

  private text(s: string): string {
    return this.transloco.translate(s);
  }

  private karteAnlegen(): void {
    const m = L.map(this.element().nativeElement, { zoomControl: false }).setView([46.8, 8.2], 8);
    L.control.zoom({ position: 'bottomright' }).addTo(m);
    L.control.scale({ imperial: false, position: 'bottomright' }).addTo(m);
    for (const e of EBENEN) {
      this.ebenen.set(e, L.layerGroup().addTo(m));
    }
    // Verschieben von Hand beendet die automatische Übersicht.
    m.on('movestart', () => {
      if (!this.eigeneBewegung) {
        this.uebersicht.set(false);
      }
    });
    this.karte.set(m);
  }

  private grundkarteZeigen(): void {
    const m = this.karte();
    const e = this.bild.value()?.lagebild.einstellungen;
    if (!m || !e?.karten.length) {
      return;
    }
    const k =
      e.karten.find((x) => x.schluessel === this.karteGewaehlt()) ??
      e.karten.find((x) => x.schluessel === e.standardKarte) ??
      e.karten[0];
    if (this.grund?._schluessel === k.schluessel) {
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

  private zeichnen(): void {
    const m = this.karte();
    const l = this.ansicht.value()?.lage;
    const b = this.bild.value()?.lagebild;
    const g = this.gebiet();
    if (!m) {
      return;
    }
    for (const z of this.ebenen.values()) {
      z.clearLayers();
    }
    if (!l) {
      return;
    }
    const gebiet = this.ebenen.get('gebiet')!;
    g?.teile.forEach((t) => {
      if (t.kreis) {
        gebiet.addLayer(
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
        gebiet.addLayer(
          L.polygon(
            f.map((p) => [p.lat, p.lon]),
            { color: GEBIET, weight: 1, fillOpacity: 0.28, interactive: false },
          ),
        ),
      );
      t.linien.forEach((x) =>
        gebiet.addLayer(
          L.polyline(
            x.map((p) => [p.lat, p.lon]),
            { color: GEBIET, weight: 3, interactive: false },
          ),
        ),
      );
    });
    const unbekannt = this.text('lage.unbekannt');
    if (b?.pls) {
      gebiet.addLayer(marke([Number(b.pls.breite), Number(b.pls.laenge)], 'PLS', '#c0392b', 'PLS'));
    }
    b?.rettlingPls.forEach((r) => {
      const rt = l.rettlinge.find((x) => x.id === r.rettlingId);
      gebiet.addLayer(
        marke(
          [Number(r.breite), Number(r.laenge)],
          'PLS' + (rt ? ' ' + rt.nummer : ''),
          '#c0392b',
          rt ? rettlingName(rt, unbekannt) : 'PLS',
        ),
      );
    });
    const markierungen = this.ebenen.get('markierungen')!;
    for (const mk of b?.markierungen ?? []) {
      const farbe = farbeOk(mk.farbe);
      const pts = mk.punkte.map((p) => [Number(p[0]), Number(p[1])] as [number, number]);
      if (!pts.length) {
        continue;
      }
      markierungen.addLayer(
        mk.form === 'Punkt'
          ? L.marker(pts[0], {
              title: mk.name,
              icon: L.divIcon({
                className: 'sw-marke',
                html: `<span class="sw-punkt" style="background:${farbe}"></span><b translate="no">${esc(mk.name)}</b>`,
                iconSize: [32, 32],
                iconAnchor: [16, 16],
              }),
            })
          : mk.form === 'Linie'
            ? L.polyline(pts, { color: farbe, weight: 4 })
            : L.polygon(pts, { color: farbe, weight: 2, fillOpacity: 0.2 }),
      );
    }
    const personen = this.ebenen.get('personen')!;
    const rolle = (id: string | null) =>
      farbeOk(l.spezialrollen.find((r) => r.id === id)?.farbe, '#2a7de1');
    for (const k of l.einsatzkraefte) {
      if (k.breite != null && k.laenge != null) {
        personen.addLayer(
          marke(
            [Number(k.breite), Number(k.laenge)],
            k.name.slice(0, 2).toUpperCase(),
            rolle(k.spezialrolleId),
            k.name,
          ),
        );
      }
    }
    for (const x of l.externe) {
      if (x.breite != null && x.laenge != null) {
        personen.addLayer(
          marke(
            [Number(x.breite), Number(x.laenge)],
            (x.kuerzel || x.name).slice(0, 3),
            farbeOk(x.farbe, '#555'),
            x.name,
          ),
        );
      }
    }
    for (const r of l.rettlinge) {
      if (r.breite != null && r.laenge != null) {
        personen.addLayer(
          marke(
            [Number(r.breite), Number(r.laenge)],
            'R' + r.nummer,
            r.gerettet ? '#1e9e4a' : '#d35400',
            rettlingName(r, unbekannt),
          ),
        );
      }
    }
    untracked(() => this.einpassen(false));
  }

  /** Übersicht über Suchgebiet, PLS, Personen und Markierungen (OE-04). */
  private einpassen(immer: boolean): void {
    const m = this.karte();
    if (!m || (!immer && !this.uebersicht())) {
      return;
    }
    const grenzen = L.latLngBounds([]);
    for (const [e, z] of this.ebenen) {
      if (!this.sichtbar().has(e as Ebene)) {
        continue;
      }
      z.eachLayer((x) => {
        const y = x as L.Layer & { getBounds?: () => L.LatLngBounds; getLatLng?: () => L.LatLng };
        if (y.getBounds) {
          grenzen.extend(y.getBounds());
        } else if (y.getLatLng) {
          grenzen.extend(y.getLatLng());
        }
      });
    }
    if (!grenzen.isValid()) {
      return;
    }
    this.eigeneBewegung = true;
    m.fitBounds(grenzen, { padding: [50, 50], maxZoom: 16, animate: false });
    this.eigeneBewegung = false;
  }
}

function marke(p: L.LatLngExpression, kurz: string, farbe: string, titel: string): L.Marker {
  return L.marker(p, {
    title: titel,
    icon: L.divIcon({
      className: 'sw-marke',
      html: `<span class="sw-kuerzel" style="background:${farbeOk(farbe)}" translate="no">${esc(kurz)}</span>`,
      iconSize: [30, 30],
      iconAnchor: [15, 15],
    }),
  });
}
