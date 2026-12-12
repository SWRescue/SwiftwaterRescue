import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  resource,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { mandantInfoAbfragen } from '../../core/api/generiert/fn/plattform/mandant-info-abfragen';
import { rechtlicheSeiteAbfragen } from '../../core/api/generiert/fn/verwaltung/rechtliche-seite-abfragen';
import { Datenquelle } from '../../core/api/generiert/models/datenquelle';
import { fehlerSchluessel } from '../../core/fehler';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { Versionszeile } from '../../shared/version/versionszeile';

/** Bibliotheken der App mit Lizenz (RC-03). */
export const BIBLIOTHEKEN: readonly { name: string; lizenz: string; link: string }[] = [
  { name: 'Angular', lizenz: 'MIT', link: 'https://angular.dev/license' },
  { name: 'Transloco', lizenz: 'MIT', link: 'https://github.com/jsverse/transloco' },
  { name: 'RxJS', lizenz: 'Apache-2.0', link: 'https://rxjs.dev' },
  { name: 'Leaflet', lizenz: 'BSD-2-Clause', link: 'https://leafletjs.com' },
  { name: 'leaflet-rotate', lizenz: 'GPL-3.0', link: 'https://github.com/Raruto/leaflet-rotate' },
  { name: 'protomaps-leaflet', lizenz: 'BSD-3-Clause', link: 'https://github.com/protomaps' },
  {
    name: 'LiveKit Client',
    lizenz: 'Apache-2.0',
    link: 'https://github.com/livekit/client-sdk-js',
  },
  {
    name: 'ASP.NET Core SignalR Client',
    lizenz: 'MIT',
    link: 'https://github.com/dotnet/aspnetcore',
  },
  {
    name: 'Firebase JS SDK',
    lizenz: 'Apache-2.0',
    link: 'https://github.com/firebase/firebase-js-sdk',
  },
  {
    name: 'qrcode-generator',
    lizenz: 'MIT',
    link: 'https://github.com/kazuhikoarase/qrcode-generator',
  },
  {
    name: '.NET, ASP.NET Core, Entity Framework Core',
    lizenz: 'MIT',
    link: 'https://dotnet.microsoft.com',
  },
  { name: 'BCrypt.Net-Next', lizenz: 'MIT', link: 'https://github.com/BcryptNet/bcrypt.net' },
  { name: 'MailKit', lizenz: 'MIT', link: 'https://github.com/jstedfast/MailKit' },
  { name: 'Npgsql', lizenz: 'PostgreSQL', link: 'https://www.npgsql.org' },
  { name: 'PdfPig', lizenz: 'Apache-2.0', link: 'https://github.com/UglyToad/PdfPig' },
  {
    name: 'Liberation Sans (Schrift der PDF)',
    lizenz: 'OFL-1.1',
    link: 'https://github.com/liberationfonts/liberation-fonts',
  },
];

/** Bereiche der Datenquellen in der Reihenfolge der Seite. */
export const BEREICHE = ['karte', 'geodaten', 'helikopter', 'hydro'] as const;

/** Datenquellen nach Bereich; unbekannte Bereiche am Ende. */
export function nachBereich(
  quellen: readonly Datenquelle[],
): { bereich: string; quellen: Datenquelle[] }[] {
  const reihenfolge = [...BEREICHE, ...new Set(quellen.map((q) => q.bereich))].filter(
    (b, i, a) => a.indexOf(b) === i,
  );
  return reihenfolge
    .map((bereich) => ({ bereich, quellen: quellen.filter((q) => q.bereich === bereich) }))
    .filter((g) => g.quellen.length > 0);
}

/** Nur http(s)-Links anzeigen. */
export const sichererLink = (link: string | null | undefined): string | null =>
  link && /^https?:\/\//i.test(link) ? link : null;

/**
 * Seite «Impressum, Lizenzen & Datenschutz» ohne Anmeldung (RC-01 bis RC-04). Ohne Organisation in der Adresse nur
 * die allgemeinen Teile (Verwendungseinschränkungen, Bibliotheken, Datenschutz), mit Organisation zusätzlich deren
 * Angaben, Logo und Datenquellen gemäss den aktuellen Einstellungen.
 */
@Component({
  selector: 'sw-rechtliches',
  imports: [TranslocoDirective, DatePipe, RouterLink, Karte, Meldung, Versionszeile],
  template: `
    <main *transloco="let t" class="seite">
      @let a = seite.value()?.angaben;
      <header class="kopf-rechtliches">
        @if (logo(); as l) {
          <img class="logo" [src]="l" alt="" data-test="logo" />
        }
        <div>
          <h1>{{ t('rechtliches.titel') }}</h1>
          @if (name(); as n) {
            <p class="organisation" translate="no" data-test="organisation">{{ n }}</p>
          }
        </div>
      </header>
      <nav class="sprungmarken">
        <a href="#impressum">{{ t('rechtliches.impressum') }}</a>
        <a href="#lizenzen">{{ t('rechtliches.lizenzen') }}</a>
        <a href="#datenschutz">{{ t('rechtliches.datenschutz') }}</a>
      </nav>
      @if (seite.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }

      <sw-karte id="impressum" [titel]="t('rechtliches.impressum')">
        @if (mandant()) {
          <dl class="angaben" data-test="impressum">
            @if (name(); as n) {
              <dt>{{ t('rechtliches.feld_name') }}</dt>
              <dd translate="no">{{ n }}</dd>
            }
            @if (a?.adresse; as x) {
              <dt>{{ t('rechtliches.feld_adresse') }}</dt>
              <dd class="mehrzeilig" translate="no">{{ x }}</dd>
            }
            @if (a?.kontakt; as x) {
              <dt>{{ t('rechtliches.feld_kontakt') }}</dt>
              <dd class="mehrzeilig" translate="no">{{ x }}</dd>
            }
            @if (a?.verantwortlich; as x) {
              <dt>{{ t('rechtliches.feld_verantwortlich') }}</dt>
              <dd translate="no">{{ x }}</dd>
            }
            @if (a?.hosting; as x) {
              <dt>{{ t('rechtliches.feld_hosting') }}</dt>
              <dd class="mehrzeilig" translate="no">{{ x }}</dd>
            }
          </dl>
          @if (a?.zusatzImpressum; as x) {
            <p class="mehrzeilig" translate="no">{{ x }}</p>
          }
        }
        <h3>{{ t('rechtliches.einschraenkungen') }}</h3>
        <ul data-test="einschraenkungen">
          @for (k of einschraenkungen; track k) {
            <li>{{ t('rechtliches.einschraenkung_' + k) }}</li>
          }
        </ul>
      </sw-karte>

      <sw-karte id="lizenzen" [titel]="t('rechtliches.lizenzen')">
        <h3>{{ t('rechtliches.bibliotheken') }}</h3>
        <table class="liste">
          <tbody>
            @for (b of bibliotheken; track b.name) {
              <tr>
                <td>
                  <a [href]="b.link" target="_blank" rel="noopener noreferrer">{{ b.name }}</a>
                </td>
                <td>{{ b.lizenz }}</td>
              </tr>
            }
          </tbody>
        </table>
        @if (mandant()) {
          <h3>{{ t('rechtliches.datenquellen') }}</h3>
          <p class="hinweis">{{ t('rechtliches.datenquellen_hinweis') }}</p>
          @for (g of gruppen(); track g.bereich) {
            <h4>{{ t('rechtliches.bereich_' + g.bereich) }}</h4>
            <table class="liste" [attr.data-test]="'quellen-' + g.bereich">
              <tbody>
                @for (q of g.quellen; track q.name) {
                  <tr>
                    <td translate="no">
                      @if (link(q.link); as l) {
                        <a [href]="l" target="_blank" rel="noopener noreferrer">{{ q.name }}</a>
                      } @else {
                        {{ q.name }}
                      }
                    </td>
                    <td translate="no">{{ q.quellenangabe }}</td>
                    <td translate="no">{{ q.lizenz }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
        }
      </sw-karte>

      <sw-karte id="datenschutz" [titel]="t('rechtliches.datenschutz')">
        @for (k of datenschutz; track k) {
          <h3>{{ t('rechtliches.ds_' + k + '_titel') }}</h3>
          <p>{{ t('rechtliches.ds_' + k) }}</p>
        }
        @if (mandant()) {
          @if (a?.hosting; as x) {
            <p>
              {{ t('rechtliches.ds_ort') }} <span translate="no">{{ x }}</span>
            </p>
          }
          @if (gruppen().length) {
            <p>{{ t('rechtliches.ds_dritte_liste') }}</p>
            <ul>
              @for (g of gruppen(); track g.bereich) {
                <li>{{ t('rechtliches.bereich_' + g.bereich) }}</li>
              }
            </ul>
          }
          @if (seite.value()?.fristen?.length) {
            <h3>{{ t('rechtliches.fristen') }}</h3>
            <p>{{ t('rechtliches.fristen_hinweis') }}</p>
            <table class="liste" data-test="fristen">
              <thead>
                <tr>
                  <th>{{ t('rechtliches.frist_typ') }}</th>
                  <th>{{ t('rechtliches.frist_stufe') }}</th>
                  <th>{{ t('rechtliches.frist_einsatz') }}</th>
                  <th>{{ t('rechtliches.frist_uebung') }}</th>
                </tr>
              </thead>
              <tbody>
                @for (f of seite.value()?.fristen; track $index) {
                  <tr>
                    <td translate="no">{{ f.typname }}</td>
                    <td>{{ t('anonymisierung.stufe_' + f.stufe) }}</td>
                    <td>{{ tage(f.tageEinsatz, t) }}</td>
                    <td>{{ tage(f.tageUebung, t) }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
          @if (a?.datenschutzkontakt ?? a?.kontakt; as x) {
            <p>
              {{ t('rechtliches.ds_kontakt') }}
              <span class="mehrzeilig" translate="no" data-test="datenschutzkontakt">{{ x }}</span>
            </p>
          }
          @if (a?.zusatzDatenschutz; as x) {
            <p class="mehrzeilig" translate="no">{{ x }}</p>
          }
          @if (seite.value()?.geaendert; as g) {
            <p class="hinweis">{{ t('rechtliches.stand', { datum: (g | date: 'dd.MM.yyyy') }) }}</p>
          }
        }
      </sw-karte>
      <p>
        <a routerLink="/">{{ t('rechtliches.zurueck') }}</a>
      </p>
      <p><sw-versionszeile /></p>
    </main>
  `,
  styles: `
    .kopf-rechtliches {
      display: flex;
      gap: 1rem;
      align-items: center;
    }
    .logo {
      max-height: 4rem;
      max-width: 12rem;
      background: #fff;
      padding: 0.25rem;
      border-radius: 0.25rem;
    }
    .sprungmarken {
      display: flex;
      gap: 1rem;
      margin-bottom: 1rem;
    }
    .angaben dt {
      font-weight: bold;
    }
    .angaben dd {
      margin: 0 0 0.5rem;
    }
    .mehrzeilig {
      white-space: pre-line;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Rechtliches {
  /** Kennung der Organisation aus der Adresse, sonst nur die allgemeinen Teile. */
  readonly mandant = input<string>();
  private readonly api = inject(Api);
  protected readonly fehler = fehlerSchluessel;
  protected readonly bibliotheken = BIBLIOTHEKEN;
  protected readonly link = sichererLink;
  protected readonly einschraenkungen = [
    'notruf',
    'alarmierung',
    'schaetzung',
    'kartendaten',
    'nicht_kommerziell',
    'haftung',
  ];
  /** Frist in Tagen oder «nie» (RC-04). */
  protected tage(n: number | string | null, t: (k: string, p?: object) => string): string {
    return n == null ? t('rechtliches.frist_nie') : t('rechtliches.frist_tage', { n });
  }
  protected readonly datenschutz = ['daten', 'zweck', 'aufbewahrung', 'geraet', 'dritte', 'rechte'];

  protected readonly seite = resource({
    params: () => this.mandant() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(rechtlicheSeiteAbfragen, { mandant }),
  });
  private readonly info = resource({
    params: () => this.mandant() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(mandantInfoAbfragen, { mandant }),
  });

  protected readonly name = computed(
    () => this.seite.value()?.angaben.name ?? this.info.value()?.name ?? null,
  );
  protected readonly logo = computed(() => {
    const l = this.seite.value()?.angaben.logo;
    return l && /^data:image\/(png|jpeg|webp);base64,/.test(l) ? l : null;
  });
  protected readonly gruppen = computed(() => nachBereich(this.seite.value()?.quellen ?? []));
}
