import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Einheit, geschwindigkeitText } from '../../core/einheiten/einheiten';
import { DriftspanneDto } from '../../core/api/generiert/models/driftspanne-dto';
import { FliessvorhersageDto } from '../../core/api/generiert/models/fliessvorhersage-dto';
import { KennlinieDto } from '../../core/api/generiert/models/kennlinie-dto';
import { VorhersagepunktDto } from '../../core/api/generiert/models/vorhersagepunkt-dto';

const B = 320;
const H = 150;
const RAND = { links: 34, rechts: 6, oben: 8, unten: 18 };

/** Lineare Abbildung eines Wertebereichs auf Pixel. */
function skala(von: number, bis: number, a: number, b: number): (v: number) => number {
  const d = bis - von || 1;
  return (v) => Math.round((a + ((v - von) / d) * (b - a)) * 10) / 10;
}

/** Runde Teilung für Achsenbeschriftungen. */
export function teilung(max: number, anzahl = 4): number[] {
  if (!(max > 0)) {
    return [0];
  }
  const roh = max / anzahl;
  const p = 10 ** Math.floor(Math.log10(roh));
  const schritt = [1, 2, 2.5, 5, 10].map((f) => f * p).find((s) => s >= roh) ?? roh;
  const werte: number[] = [];
  for (let v = 0; werte.length < 2 || werte[werte.length - 1] < max - 1e-9; v += schritt) {
    werte.push(Math.round(v * 1000) / 1000);
  }
  return werte;
}

export interface Verlaufsbild {
  band: string;
  gemessen: string;
  vorhersage: string;
  jetzt: number | null;
  eingestellt: number | null;
  achse: { y: number; wert: number }[];
  tage: { x: number; text: string }[];
}

/**
 * Diagramm der Driftspanne über die Zeit (PA-10): Band tief–hoch, Mitte als Linie (gemessen ausgezogen, Vorhersage
 * gestrichelt), «jetzt» als senkrechte und die eingestellte Geschwindigkeit als waagrechte Linie. Werte in m/s.
 */
export function verlaufsbild(
  reihe: VorhersagepunktDto[],
  eingestellt: number | null,
  jetzt: number,
  faktor = 1,
): Verlaufsbild | null {
  const punkte = reihe
    .map((p) => ({
      t: Date.parse(p.zeit),
      tief: Number(p.drift.tief) * faktor,
      mitte: Number(p.drift.mitte) * faktor,
      hoch: Number(p.drift.hoch) * faktor,
      gemessen: p.gemessen,
    }))
    .filter((p) => Number.isFinite(p.t) && Number.isFinite(p.hoch));
  if (punkte.length < 2) {
    return null;
  }
  const t0 = punkte[0].t;
  const t1 = punkte[punkte.length - 1].t;
  const e = eingestellt === null ? null : eingestellt * faktor;
  const max = Math.max(...punkte.map((p) => p.hoch), e ?? 0) * 1.1;
  const achse = teilung(max);
  const yMax = achse[achse.length - 1] || max;
  const x = skala(t0, t1, RAND.links, B - RAND.rechts);
  const y = skala(0, yMax, H - RAND.unten, RAND.oben);
  const pfad = (ps: typeof punkte, wert: (p: (typeof punkte)[number]) => number) =>
    ps.map((p, i) => `${i ? 'L' : 'M'}${x(p.t)},${y(wert(p))}`).join(' ');
  const oben = punkte.map((p) => `${x(p.t)},${y(p.hoch)}`);
  const unten = [...punkte].reverse().map((p) => `${x(p.t)},${y(p.tief)}`);
  const letzteMessung = punkte.reduce((n, p, i) => (p.gemessen ? i : n), -1);
  const tage: { x: number; text: string }[] = [];
  const tag = new Date(t0);
  tag.setHours(0, 0, 0, 0);
  for (let d = tag.getTime() + 86400000; d < t1; d += 86400000) {
    const datum = new Date(d);
    tage.push({ x: x(d), text: `${datum.getDate()}.${datum.getMonth() + 1}.` });
  }
  return {
    band: `M${oben.join(' L')} L${unten.join(' L')} Z`,
    gemessen: letzteMessung > 0 ? pfad(punkte.slice(0, letzteMessung + 1), (p) => p.mitte) : '',
    vorhersage: pfad(punkte.slice(Math.max(0, letzteMessung)), (p) => p.mitte),
    jetzt: jetzt >= t0 && jetzt <= t1 ? x(jetzt) : null,
    eingestellt: e === null ? null : y(Math.min(e, yMax)),
    achse: achse.map((w) => ({ y: y(w), wert: w })),
    tage,
  };
}

/** Pegel (m ü. M.) zu einem Abfluss, linear zwischen den Kennwerten; null ohne Pegel oder ausserhalb. */
export function pegelBei(kennwerte: KennlinieDto['kennwerte'], abfluss: number): number | null {
  const p = kennwerte
    .filter((k) => k.pegel !== null)
    .map((k) => [Number(k.abfluss), Number(k.pegel)])
    .sort((a, b) => a[0] - b[0]);
  for (let i = 0; i < p.length - 1; i++) {
    if (abfluss >= p[i][0] && abfluss <= p[i + 1][0]) {
      const f = (abfluss - p[i][0]) / (p[i + 1][0] - p[i][0] || 1);
      return p[i][1] + f * (p[i + 1][1] - p[i][1]);
    }
  }
  return null;
}

export interface Kennlinienbild {
  kurve: string;
  punkte: { x: number; y: number }[];
  schwellen: { x: number; stufe: number }[];
  aktuell: { x: number; y: number } | null;
  xAchse: { x: number; wert: number }[];
  yAchse: { y: number; wert: number }[];
}

/** Diagramm v(Q) = a·Q^m mit den Messpunkten der Anpassung, den Schwellen der Gefahrenstufen und dem aktuellen Wert. */
export function kennlinienbild(k: KennlinieDto, faktor = 1): Kennlinienbild | null {
  const a = Number(k.a);
  const m = Number(k.m);
  if (!(a > 0) || !Number.isFinite(m)) {
    return null;
  }
  const qs = [
    ...k.anpassung.map((p) => Number(p[0])),
    ...k.schwellen.map(Number),
    Number(k.abflussHoch ?? 0),
    Number(k.abfluss ?? 0),
  ].filter((q) => q > 0);
  const qMax = Math.max(1, ...qs) * 1.05;
  const v = (q: number) => a * q ** m * faktor;
  const xAchse = teilung(qMax);
  const xm = xAchse[xAchse.length - 1] || qMax;
  const vMax = Math.max(v(xm), ...k.anpassung.map((p) => Number(p[1]) * faktor));
  const yAchse = teilung(vMax * 1.05);
  const ym = yAchse[yAchse.length - 1] || vMax;
  const x = skala(0, xm, RAND.links, B - RAND.rechts);
  const y = skala(0, ym, H - RAND.unten, RAND.oben);
  const kurve: string[] = [];
  for (let i = 1; i <= 60; i++) {
    const q = (xm * i) / 60;
    kurve.push(`${i === 1 ? 'M' : 'L'}${x(q)},${y(Math.min(v(q), ym))}`);
  }
  const q0 = Number(k.abfluss);
  return {
    kurve: kurve.join(' '),
    punkte: k.anpassung.map((p) => ({ x: x(Number(p[0])), y: y(Number(p[1]) * faktor) })),
    schwellen: k.schwellen.map((q, i) => ({ x: x(Number(q)), stufe: i + 2 })),
    aktuell: q0 > 0 ? { x: x(q0), y: y(Math.min(v(q0), ym)) } : null,
    xAchse: xAchse.map((w) => ({ x: x(w), wert: w })),
    yAchse: yAchse.map((w) => ({ y: y(w), wert: w })),
  };
}

export interface Profilbild {
  boden: string;
  wasser: { pfad: string; stufe: number | null; text: string }[];
  breite: number;
  tiefe: number;
}

/** Querprofil mit Wasserspiegeln: aktueller Abfluss und Gefahrenstufen (soweit die Kennwerte Pegel haben). */
export function profilbild(k: KennlinieDto): Profilbild | null {
  const p = k.profile[0];
  if (!p || p.punkte.length < 3) {
    return null;
  }
  const punkte = p.punkte.map((q) => [Number(q[0]), Number(q[1])]);
  const xs = punkte.map((q) => q[0]);
  const zs = punkte.map((q) => q[1]);
  const x = skala(Math.min(...xs), Math.max(...xs), 6, B - 6);
  const y = skala(Math.min(...zs), Math.max(...zs), H - 6, 8);
  const boden = punkte.map((q, i) => `${i ? 'L' : 'M'}${x(q[0])},${y(q[1])}`).join(' ');
  const spiegel = (z: number) => {
    const teile: string[] = [];
    let offen: number[][] = [];
    const schliessen = () => {
      if (offen.length > 1) {
        teile.push(
          `M${offen.map((q) => `${x(q[0])},${y(q[1])}`).join(' L')} L${x(offen[0][0])},${y(z)} Z`,
        );
      }
      offen = [];
    };
    for (let i = 0; i < punkte.length; i++) {
      const [x1, z1] = punkte[i];
      if (z1 < z) {
        if (!offen.length && i > 0) {
          const [x0, z0] = punkte[i - 1];
          offen.push([x0 + ((z - z0) / (z1 - z0)) * (x1 - x0), z]);
        }
        offen.push([x1, z1]);
      } else if (offen.length) {
        const [x0, z0] = punkte[i - 1];
        offen.push([x0 + ((z - z0) / (z1 - z0)) * (x1 - x0), z]);
        schliessen();
      }
    }
    schliessen();
    return teile.join(' ');
  };
  const wasser: Profilbild['wasser'] = [];
  const q0 = Number(k.abfluss);
  const z0 = q0 > 0 ? pegelBei(k.kennwerte, q0) : null;
  if (z0 !== null) {
    wasser.push({ pfad: spiegel(z0), stufe: null, text: `${z0.toFixed(2)}` });
  }
  k.schwellen.forEach((q, i) => {
    const z = pegelBei(k.kennwerte, Number(q));
    if (z !== null) {
      wasser.push({ pfad: spiegel(z), stufe: i + 2, text: `${z.toFixed(2)}` });
    }
  });
  return {
    boden,
    wasser,
    breite: Math.round(Math.max(...xs) - Math.min(...xs)),
    tiefe: Math.round((Math.max(...zs) - Math.min(...zs)) * 10) / 10,
  };
}

const STUFENFARBE: Record<number, string> = {
  2: '#fbc02d',
  3: '#ef6c00',
  4: '#c62828',
  5: '#6a1b9a',
};

/**
 * Seitenfenster «Fliessgeschwindigkeit» (PA-09, PA-10, PA-12): Abfluss der Bezugsstation, Driftspanne nach Kennlinie
 * über −12 h bis +96 h, Kennzahlen, Vorschlag und Abweichung zur eingestellten Geschwindigkeit.
 */
@Component({
  selector: 'sw-fliess',
  imports: [TranslocoDirective, DatePipe, DecimalPipe],
  template: `
    <ng-container *transloco="let t">
      @if (daten(); as d) {
        @if (d.zustand !== 'bereit') {
          <p class="hinweis" data-test="fliess-zustand">{{ t('fliess.zustand.' + d.zustand) }}</p>
        }
        @if (d.stationId) {
          <p>
            <button class="link" (click)="kennlinie.emit(d.stationId)" data-test="fliess-station">
              <b translate="no">{{ d.gewaesser }}, {{ d.name }}</b>
            </button>
            @if (d.distanzM !== null) {
              <small> · {{ +d.distanzM / 1000 | number: '1.1-1' }} km</small>
            }
            @if (d.lage) {
              <small> · {{ t('fliess.lage.' + d.lage) }}</small>
            }
          </p>
          @if (d.abfluss !== null) {
            <p>
              {{ t('umwelt.abfluss', { wert: (+d.abfluss | number: '1.1-1') }) }}
              @if (d.messzeit) {
                <small> · {{ d.messzeit | date: 'shortTime' }}</small>
              }
            </p>
          }
        }
        @if (d.abweichung; as a) {
          <p class="warnung" role="status" data-test="fliess-abweichung">
            {{
              t('fliess.abweichung', {
                stunden: a.stunden,
                spanne: spanne(a.drift),
              })
            }}
          </p>
        }
        @if (bild(); as b) {
          <svg
            class="diagramm"
            viewBox="0 0 320 150"
            role="img"
            [attr.aria-label]="t('fliess.diagramm')"
            data-test="fliess-diagramm"
          >
            @for (a of b.achse; track a.wert) {
              <line class="gitter" x1="34" x2="314" [attr.y1]="a.y" [attr.y2]="a.y" />
              <text class="achse" x="30" [attr.y]="a.y + 3" text-anchor="end">{{ a.wert }}</text>
            }
            @for (d of b.tage; track d.x) {
              <line class="gitter" [attr.x1]="d.x" [attr.x2]="d.x" y1="8" y2="132" />
              <text class="achse" [attr.x]="d.x" y="146" text-anchor="middle">{{ d.text }}</text>
            }
            <path class="band" [attr.d]="b.band" />
            @if (b.gemessen) {
              <path class="mitte" [attr.d]="b.gemessen" />
            }
            <path class="mitte vorhersage" [attr.d]="b.vorhersage" />
            @if (b.jetzt !== null) {
              <line class="jetzt" [attr.x1]="b.jetzt" [attr.x2]="b.jetzt" y1="8" y2="132" />
            }
            @if (b.eingestellt !== null) {
              <line
                class="eingestellt"
                x1="34"
                x2="314"
                [attr.y1]="b.eingestellt"
                [attr.y2]="b.eingestellt"
              />
            }
          </svg>
          <p class="legende">
            <small>{{ t('fliess.legende', { einheit: einheitText() }) }}</small>
          </p>
        }
        @if (d.kennzahlen.length) {
          <table class="tabelle" data-test="fliess-kennzahlen">
            <thead>
              <tr>
                <th></th>
                <th>{{ t('fliess.abfluss_kurz') }}</th>
                <th>{{ t('fliess.drift') }}</th>
              </tr>
            </thead>
            <tbody>
              @for (k of d.kennzahlen; track k.stunden) {
                <tr>
                  <td>{{ +k.stunden ? t('fliess.in_h', { h: k.stunden }) : t('fliess.jetzt') }}</td>
                  <td>{{ +k.abfluss | number: '1.0-1' }}</td>
                  <td>{{ spanne(k.drift) }}</td>
                </tr>
              }
            </tbody>
          </table>
        }
        @if (d.vorschlag; as v) {
          <div class="vorschlag" data-test="fliess-vorschlag">
            <span>
              {{ t('fliess.vorschlag', { wert: wert(v.mitte), spanne: spanne(v) }) }}
            </span>
            @if (bearbeiten()) {
              <button
                class="primaer"
                data-test="fliess-uebernehmen"
                (click)="uebernehmen.emit(+v.mitte)"
              >
                {{ t('fliess.uebernehmen') }}
              </button>
            }
          </div>
        }
        @if (d.quelle) {
          <p class="hinweis">
            {{ t('fliess.quelle.' + d.quelle) }}
            @if (d.meldung) {
              · {{ t('kennlinie.meldung.' + d.meldung) }}
            }
          </p>
        }
        @if (d.vorhersageAusgabe) {
          <p class="hinweis">
            {{ t('fliess.ausgabe', { zeit: (d.vorhersageAusgabe | date: 'short') }) }}
          </p>
        } @else if (d.zustand === 'bereit') {
          <p class="hinweis">{{ t('fliess.ohne_vorhersage') }}</p>
        }
        @if (d.letzte; as l) {
          <p class="hinweis" data-test="fliess-letzte">
            {{ t('fliess.letzte', { zeit: (l.zeit | date: 'shortTime') }) }}
            <span>{{ l.titel }}: {{ l.text }}</span>
          </p>
        }
        <p class="hinweis">{{ t('fliess.hinweis') }}</p>
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </ng-container>
  `,
  styles: `
    .diagramm {
      width: 100%;
      height: auto;
      display: block;
    }
    .band {
      fill: var(--akzent, #1565c0);
      opacity: 0.2;
    }
    .mitte {
      fill: none;
      stroke: var(--akzent, #1565c0);
      stroke-width: 2;
    }
    .vorhersage {
      stroke-dasharray: 4 3;
    }
    .jetzt {
      stroke: currentColor;
      stroke-width: 1;
      opacity: 0.6;
    }
    .eingestellt {
      stroke: #c62828;
      stroke-dasharray: 2 2;
    }
    .gitter {
      stroke: currentColor;
      opacity: 0.12;
    }
    .achse {
      font-size: 9px;
      fill: currentColor;
      opacity: 0.7;
    }
    .vorschlag {
      display: flex;
      gap: 0.5rem;
      align-items: center;
      flex-wrap: wrap;
      margin: 0.5rem 0;
    }
    .warnung {
      color: var(--fehler, #c62828);
      font-weight: 600;
    }
    .tabelle {
      width: 100%;
      border-collapse: collapse;
    }
    .tabelle td,
    .tabelle th {
      text-align: left;
      padding: 0.15rem 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Fliess {
  private readonly transloco = inject(TranslocoService);
  readonly daten = input<FliessvorhersageDto | null>(null);
  readonly einheit = input<Einheit>('kmh');
  /** Darf die Fliessgeschwindigkeit setzen (Einsatzleitung). */
  readonly bearbeiten = input(false);
  /** Vorschlag in m/s übernehmen. */
  readonly uebernehmen = output<number>();
  /** Kennlinie der Station anzeigen. */
  readonly kennlinie = output<string>();

  protected readonly faktor = computed(() => (this.einheit() === 'ms' ? 1 : 3.6));
  protected readonly einheitText = computed(() => (this.einheit() === 'ms' ? 'm/s' : 'km/h'));
  protected readonly bild = computed(() => {
    const d = this.daten();
    if (!d?.reihe.length) {
      return null;
    }
    return verlaufsbild(
      d.reihe,
      d.eingestellt === null ? null : Number(d.eingestellt),
      Date.now(),
      this.faktor(),
    );
  });

  protected wert(ms: number | string): string {
    return geschwindigkeitText(ms, this.einheit(), this.transloco.getActiveLang());
  }

  protected spanne(d: DriftspanneDto): string {
    const f = this.faktor();
    const z = new Intl.NumberFormat('de-CH', { maximumFractionDigits: 1 });
    return `${z.format(Number(d.tief) * f)}–${z.format(Number(d.hoch) * f)} ${this.einheitText()}`;
  }
}

/** Kennlinie einer Station (PA-09): Querprofil mit Wasserspiegeln, v(Q) mit Messpunkten und Kennwerte. */
@Component({
  selector: 'sw-kennlinie',
  imports: [TranslocoDirective, DatePipe, DecimalPipe],
  template: `
    <ng-container *transloco="let t">
      @let k = kennlinie();
      <h3 translate="no">{{ k.gewaesser }}, {{ k.name }}</h3>
      <p>
        {{ t('fliess.quelle.' + k.quelle) }}
        @if (k.manuell) {
          · {{ t('kennlinie.manuell') }}
        }
        <small> · {{ k.aktualisiert | date: 'short' }}</small>
      </p>
      @if (k.meldung) {
        <p class="hinweis" data-test="kennlinie-meldung">
          {{ t('kennlinie.meldung.' + k.meldung) }}
        </p>
      }
      @if (k.a !== null && k.m !== null) {
        <p translate="no" data-test="kennlinie-formel">
          v = {{ +k.a | number: '1.3-3' }} · Q<sup>{{ +k.m | number: '1.3-3' }}</sup>
          @if (k.r2 !== null) {
            <small> (R² {{ +k.r2 | number: '1.2-2' }})</small>
          }
        </p>
      }
      @if (k.geschwindigkeit !== null && k.abfluss !== null) {
        <p>
          {{
            t('kennlinie.aktuell', {
              abfluss: (+k.abfluss | number: '1.1-1'),
              wert: wert(k.geschwindigkeit),
            })
          }}
          @if (k.drift; as d) {
            <small> · {{ t('fliess.drift') }} {{ wert(d.tief) }} – {{ wert(d.hoch) }}</small>
          }
        </p>
      }
      @if (profil(); as p) {
        <h4>{{ t('kennlinie.profil') }}</h4>
        <svg
          class="diagramm"
          viewBox="0 0 320 150"
          role="img"
          [attr.aria-label]="t('kennlinie.profil')"
        >
          @for (w of p.wasser; track $index) {
            <path
              class="wasser"
              [attr.d]="w.pfad"
              [style.fill]="w.stufe ? farbe(w.stufe) : null"
              [style.opacity]="w.stufe ? 0.25 : null"
            />
          }
          <path class="boden" [attr.d]="p.boden" />
        </svg>
        <p class="legende">
          <small>
            {{ t('kennlinie.profil_text', { breite: p.breite, tiefe: p.tiefe }) }}
            @for (w of p.wasser; track $index) {
              @if (w.stufe) {
                · <span [style.color]="farbe(w.stufe)">■</span>
                {{ t('umwelt.gefahrenstufe', { stufe: w.stufe }) }}
              } @else {
                · <span class="blau">■</span> {{ t('kennlinie.jetzt') }}
              }
            }
          </small>
        </p>
      }
      @if (bild(); as b) {
        <h4>{{ t('kennlinie.kurve') }}</h4>
        <svg
          class="diagramm"
          viewBox="0 0 320 150"
          role="img"
          [attr.aria-label]="t('kennlinie.kurve')"
          data-test="kennlinie-kurve"
        >
          @for (a of b.yAchse; track a.wert) {
            <line class="gitter" x1="34" x2="314" [attr.y1]="a.y" [attr.y2]="a.y" />
            <text class="achse" x="30" [attr.y]="a.y + 3" text-anchor="end">{{ a.wert }}</text>
          }
          @for (a of b.xAchse; track a.wert) {
            <text class="achse" [attr.x]="a.x" y="146" text-anchor="middle">{{ a.wert }}</text>
          }
          @for (s of b.schwellen; track s.stufe) {
            <line
              [attr.x1]="s.x"
              [attr.x2]="s.x"
              y1="8"
              y2="132"
              [style.stroke]="farbe(s.stufe)"
              stroke-dasharray="3 2"
            />
          }
          @for (p of b.punkte; track $index) {
            <circle class="punkt" [attr.cx]="p.x" [attr.cy]="p.y" r="1.6" />
          }
          <path class="linie" [attr.d]="b.kurve" />
          @if (b.aktuell; as a) {
            <circle class="aktuell" [attr.cx]="a.x" [attr.cy]="a.y" r="4" />
          }
        </svg>
        <p class="legende">
          <small>{{ t('kennlinie.kurve_text', { einheit: einheitText() }) }}</small>
        </p>
      }
      @if (k.kennwerte.length) {
        <table class="tabelle" data-test="kennlinie-kennwerte">
          <thead>
            <tr>
              <th>Q m³/s</th>
              <th>{{ t('kennlinie.pegel') }}</th>
              <th>A m²</th>
              <th>v</th>
            </tr>
          </thead>
          <tbody>
            @for (w of k.kennwerte; track $index) {
              <tr>
                <td>{{ +w.abfluss | number: '1.0-1' }}</td>
                <td>{{ w.pegel === null ? '–' : (+w.pegel | number: '1.2-2') }}</td>
                <td>{{ w.flaeche === null ? '–' : (+w.flaeche | number: '1.0-1') }}</td>
                <td>{{ wert(w.geschwindigkeit) }}</td>
              </tr>
            }
          </tbody>
        </table>
      }
      @if (k.quelle === 'strickler' && k.gefaelle !== null) {
        <p class="hinweis">
          {{
            t('kennlinie.strickler', {
              gefaelle: (+k.gefaelle * 1000 | number: '1.1-1'),
              breite: (+(k.sohlenbreite ?? 0) | number: '1.0-0'),
            })
          }}
        </p>
      }
      <p class="hinweis">{{ t('kennlinie.quelle_bafu') }}</p>
    </ng-container>
  `,
  styles: `
    .diagramm {
      width: 100%;
      height: auto;
      display: block;
    }
    .boden {
      fill: none;
      stroke: #6d4c41;
      stroke-width: 2;
    }
    .wasser {
      fill: #42a5f5;
      opacity: 0.45;
    }
    .blau {
      color: #42a5f5;
    }
    .linie {
      fill: none;
      stroke: var(--akzent, #1565c0);
      stroke-width: 2;
    }
    .punkt {
      fill: currentColor;
      opacity: 0.35;
    }
    .aktuell {
      fill: #c62828;
    }
    .gitter {
      stroke: currentColor;
      opacity: 0.12;
    }
    .achse {
      font-size: 9px;
      fill: currentColor;
      opacity: 0.7;
    }
    .tabelle {
      width: 100%;
      border-collapse: collapse;
    }
    .tabelle td,
    .tabelle th {
      text-align: left;
      padding: 0.15rem 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Kennlinie {
  private readonly transloco = inject(TranslocoService);
  readonly kennlinie = input.required<KennlinieDto>();
  readonly einheit = input<Einheit>('kmh');

  protected readonly einheitText = computed(() => (this.einheit() === 'ms' ? 'm/s' : 'km/h'));
  protected readonly bild = computed(() =>
    kennlinienbild(this.kennlinie(), this.einheit() === 'ms' ? 1 : 3.6),
  );
  protected readonly profil = computed(() => profilbild(this.kennlinie()));

  protected farbe(stufe: number): string {
    return STUFENFARBE[stufe] ?? '#888';
  }

  protected wert(ms: number | string): string {
    return geschwindigkeitText(ms, this.einheit(), this.transloco.getActiveLang());
  }
}
