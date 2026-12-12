import { AssistentFenster } from '../assistent/assistent-fenster';
import { DatePipe } from '@angular/common';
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
import { RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { einsatzstatistikAbfragen } from '../../core/api/generiert/fn/einsatz/einsatzstatistik-abfragen';
import { personenstatistikAbfragen } from '../../core/api/generiert/fn/einsatz/personenstatistik-abfragen';
import { einsatzkonfigurationAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatzkonfiguration-abfragen';
import { fehlerSchluessel } from '../../core/fehler';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { speichern } from '../dokumente/dateien';
import { farbeOk } from '../lage/grundkarte';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Einsatzarchiv } from './einsatzarchiv';
import { Monatsbalken, StatistikFilterFelder } from './statistik-filter';
import { Art, Zeitraum, dauer, grenzen, km, minuten, personenCsv } from './statistik-werte';

const TYP_KEY = 'sw.statistik.typ';
const lesen = (k: string): string => globalThis.localStorage?.getItem(k) ?? '';

/**
 * Einsatzstatistik (LO-02) und Statistik pro Person mit CSV (LO-05); Recht «Alle Einsätze auswerten». Mit den
 * Rechten des After Action Review nur die Einsatzliste mit dem Zustand des Review (LO-13); mit dem Recht
 * «Einsatzarchiv exportieren» je Einsatz das Archiv (LO-22).
 */
@Component({
  selector: 'sw-statistik',
  imports: [
    TranslocoDirective,
    DatePipe,
    FormsModule,
    RouterLink,
    Karte,
    Meldung,
    StatistikFilterFelder,
    Monatsbalken,
    Einsatzarchiv,
    AssistentFenster,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('statistik.titel') }}</h2>
      <sw-statistik-filter [(zeitraum)]="zeitraum" [(art)]="art" [(typ)]="typ" [typen]="typen()" />
      <sw-assistent funktion="stats" />
      <nav class="reiter" [attr.aria-label]="t('statistik.titel')">
        <button
          type="button"
          [class.aktiv]="reiter() === 'einsaetze'"
          (click)="reiter.set('einsaetze')"
          data-test="reiter-einsaetze"
        >
          {{ t('statistik.einsaetze') }}
        </button>
        @if (alles()) {
          <button
            type="button"
            [class.aktiv]="reiter() === 'personen'"
            (click)="reiter.set('personen')"
            data-test="reiter-personen"
          >
            {{ t('statistik.personen') }}
          </button>
        }
      </nav>

      @if (reiter() === 'einsaetze') {
        @if (einsaetze.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        @if (einsaetze.value(); as d) {
          <sw-karte>
            <h3>{{ t('statistik.je_typ') }}</h3>
            <div class="tabelle">
              <table class="liste" data-test="statistik-typen">
                <thead>
                  <tr>
                    <th>{{ t('statistik.typ') }}</th>
                    <th>{{ t('statistik.anzahl') }}</th>
                    <th>{{ t('statistik.art_uebung') }}</th>
                    <th>{{ t('statistik.dauer_mittel') }}</th>
                    <th>{{ t('statistik.dauer_summe') }}</th>
                    <th>{{ t('statistik.teilnehmende_mittel') }}</th>
                    <th>{{ t('statistik.reaktion') }}</th>
                    <th>{{ t('statistik.rettlinge') }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (k of d.typen; track k.einsatztypId) {
                    <tr>
                      <td>
                        <span class="punkt" [style.background]="farbe(k.typfarbe)"></span>
                        <span translate="no">{{ k.typname }}</span>
                      </td>
                      <td>{{ k.anzahl }}</td>
                      <td>{{ k.uebungen }}</td>
                      <td>{{ dauer(k.dauerMittel) }}</td>
                      <td>{{ dauer(k.dauerSekunden) }}</td>
                      <td>{{ k.teilnehmendeMittel }}</td>
                      <td>{{ minuten(k.reaktionMittel) }}</td>
                      <td>{{ k.rettlinge }}</td>
                    </tr>
                  } @empty {
                    <tr>
                      <td class="hinweis">{{ t('statistik.keine') }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </sw-karte>
          <sw-karte>
            <div class="tabelle">
              <table class="liste" data-test="statistik-einsaetze">
                <tbody>
                  @for (e of d.einsaetze; track e.id) {
                    <tr>
                      <td>
                        <span class="punkt" [style.background]="farbe(e.typfarbe)"></span>
                        <span translate="no">{{ e.typname }}</span>
                        @if (e.uebung) {
                          <span class="chip">{{ t('statistik.art_uebung') }}</span>
                        }
                      </td>
                      <td translate="no">{{ e.meldung }}</td>
                      <td>{{ e.alarmzeit | date: 'dd.MM.yyyy HH:mm' }}</td>
                      <td>{{ t('statistik.teilnehmende_n', { n: e.teilnehmende }) }}</td>
                      <td>
                        <span class="chip" data-test="review-zustand">{{
                          t('review.status_' + (e.review ?? 'keins'))
                        }}</span>
                      </td>
                      <td class="knoepfe">
                        @if (reviews() && e.review !== 'gesperrt') {
                          <a [routerLink]="['..', 'reviews', e.id]" data-test="einsatz-review">{{
                            t('review.titel')
                          }}</a>
                        }
                        @if (alles()) {
                          <button
                            type="button"
                            (click)="personenVon(e.id)"
                            data-test="einsatz-personen"
                          >
                            {{ t('statistik.personen') }}
                          </button>
                        }
                        @if (e.aufgezeichnet) {
                          <a [routerLink]="['..', 'aufzeichnungen', e.id]">{{
                            t('aufzeichnung.replay')
                          }}</a>
                        }
                        @if (archiv()) {
                          <button
                            type="button"
                            (click)="archivFuer.set(e.id)"
                            data-test="einsatz-archiv"
                          >
                            {{ t('archiv.titel') }}
                          </button>
                        }
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </sw-karte>
          @if (archivFuer(); as id) {
            <sw-karte>
              <sw-einsatzarchiv [einsatzId]="id" (geschlossen)="archivFuer.set('')" />
            </sw-karte>
          }
        }
      } @else {
        @if (einsatz(); as id) {
          <p>
            {{ t('statistik.nur_einsatz') }}
            <button type="button" (click)="einsatz.set('')" data-test="einsatz-aufheben">
              {{ t('statistik.alle_einsaetze') }}
            </button>
          </p>
        }
        @if (personen.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        @if (personen.value(); as d) {
          <sw-karte>
            <h3>{{ t('statistik.pro_monat') }}</h3>
            <sw-monatsbalken [monate]="d.monate" />
          </sw-karte>
          <sw-karte>
            <p class="knoepfe">
              <button
                type="button"
                [disabled]="!d.personen.length"
                (click)="csv()"
                data-test="statistik-csv"
              >
                {{ t('statistik.csv') }}
              </button>
            </p>
            <div class="tabelle">
              <table class="liste" data-test="statistik-personen">
                <thead>
                  <tr>
                    <th>{{ t('statistik.person') }}</th>
                    <th>{{ t('statistik.art_einsatz') }}</th>
                    <th>{{ t('statistik.art_uebung') }}</th>
                    <th>{{ t('statistik.einsatzzeit') }}</th>
                    <th>{{ t('statistik.reaktion') }}</th>
                    <th>{{ t('statistik.eintreffen') }}</th>
                    <th>{{ t('statistik.vor_ort') }}</th>
                    <th>{{ t('statistik.wasserzeit') }}</th>
                    <th>{{ t('statistik.suchgebiet') }}</th>
                    <th>{{ t('statistik.fahrten') }}</th>
                    <th>{{ t('statistik.weg') }}</th>
                    <th>{{ t('statistik.einrueckoptionen') }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (p of d.personen; track p.kontoId) {
                    <tr>
                      <td translate="no">{{ p.name }}</td>
                      <td>
                        <span
                          class="balken"
                          [style.width.%]="anteil(+p.einsaetze + +p.uebungen)"
                        ></span>
                        {{ p.einsaetze }}
                      </td>
                      <td>{{ p.uebungen }}</td>
                      <td>{{ dauer(p.sekunden) }}</td>
                      <td>{{ minuten(p.reaktionMittel) }}</td>
                      <td>{{ minuten(p.eintreffMittel ?? null) }}</td>
                      <td>{{ dauer(p.vorOrtSekunden ?? 0) }}</td>
                      <td>{{ dauer(p.wassersekunden ?? 0) }}</td>
                      <td>{{ p.suchgebiet ?? 0 }}</td>
                      <td>{{ p.fahrten ?? 0 }} · {{ km(+(p.fahrtMeter ?? 0)) }}</td>
                      <td>{{ km(p.meter) }}</td>
                      <td>
                        @for (o of p.einrueckoptionen; track o.name) {
                          <span class="chip"
                            ><span translate="no">{{ o.name }}</span> {{ o.anzahl }}</span
                          >
                        }
                      </td>
                    </tr>
                  } @empty {
                    <tr>
                      <td class="hinweis">{{ t('statistik.keine') }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <p class="hinweis">{{ t('statistik.hinweis_personen') }}</p>
          </sw-karte>
        }
      }
    </section>
  `,
  styles: `
    .reiter {
      display: flex;
      gap: 0.5rem;
      margin-bottom: 1rem;
    }
    .reiter .aktiv {
      border-color: var(--ex);
    }
    .balken {
      display: inline-block;
      height: 0.6rem;
      max-width: 5rem;
      background: var(--ok);
      margin-right: 0.3rem;
    }
    .chip {
      margin-right: 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Statistik {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly fehler = fehlerSchluessel;
  protected readonly farbe = (f: string) => farbeOk(f);
  protected readonly dauer = dauer;
  protected readonly minuten = minuten;
  protected readonly km = km;

  /** Recht «Alle Einsätze auswerten»; ohne es nur die Liste für After Action Reviews (LO-13). */
  protected readonly alles = this.kontext.darf('stats');
  private readonly reviewsErstellen = this.kontext.darf('aar');
  private readonly reviewsFreigeben = this.kontext.darf('aar_rel');
  protected readonly reviews = computed(
    () => this.alles() || this.reviewsErstellen() || this.reviewsFreigeben(),
  );
  /** Recht «Einsatzarchiv exportieren» (LO-22). */
  protected readonly archiv = this.kontext.darf('archive');
  protected readonly archivFuer = signal('');
  protected readonly reiter = signal<'einsaetze' | 'personen'>('einsaetze');
  protected readonly zeitraum = signal<Zeitraum>({ art: 'gesamt' });
  protected readonly art = signal<Art>('alle');
  /** Der Typfilter wird je Organisation gemerkt (LO-02). */
  protected readonly typ = signal(lesen(TYP_KEY));
  protected readonly einsatz = signal('');

  private readonly konfiguration = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(einsatzkonfigurationAbfragen, { mandant }),
  });
  protected readonly typen = computed(
    () => this.konfiguration.value()?.einsatztypen.map((t) => ({ id: t.id, name: t.name })) ?? [],
  );

  private readonly filter = computed(() => {
    const mandant = this.kontext.kennung();
    if (!mandant) {
      return undefined;
    }
    const typ = this.typ();
    return {
      mandant,
      ...grenzen(this.zeitraum()),
      art: this.art(),
      typ: typ ? [typ] : undefined,
    };
  });

  protected readonly einsaetze = resource({
    params: () => (this.reiter() === 'einsaetze' ? this.filter() : undefined),
    loader: ({ params }) => this.api.invoke(einsatzstatistikAbfragen, params),
  });
  protected readonly personen = resource({
    params: () => {
      const f = this.reiter() === 'personen' ? this.filter() : undefined;
      return f && { ...f, einsatz: this.einsatz() || undefined };
    },
    loader: ({ params }) => this.api.invoke(personenstatistikAbfragen, params),
  });

  private readonly maxPerson = computed(() =>
    Math.max(1, ...(this.personen.value()?.personen ?? []).map((p) => +p.einsaetze + +p.uebungen)),
  );

  constructor() {
    effect(() => {
      const typ = this.typ();
      globalThis.localStorage?.setItem(TYP_KEY, typ);
    });
  }

  protected anteil(n: number): number {
    return (n / this.maxPerson()) * 100;
  }

  protected personenVon(id: string): void {
    this.einsatz.set(id);
    this.reiter.set('personen');
  }

  protected csv(): void {
    const personen = this.personen.value()?.personen ?? [];
    const kopf = [
      'statistik.person',
      'statistik.art_einsatz',
      'statistik.art_uebung',
      'statistik.einsatzzeit',
      'statistik.reaktion',
      'statistik.eintreffen',
      'statistik.vor_ort',
      'statistik.wasserzeit',
      'statistik.suchgebiet',
      'statistik.fahrten',
      'statistik.fahrt_km',
      'statistik.weg',
      'statistik.einrueckoptionen',
    ].map((k) => this.transloco.translate(k));
    const blob = new Blob([personenCsv(personen, kopf)], { type: 'text/csv;charset=utf-8' });
    speichern(blob, `statistik-personen-${new Date().toISOString().slice(0, 10)}.csv`, false);
  }
}
