import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { geodatenQuelleTesten } from '../../core/api/generiert/fn/plattform-administration/geodaten-quelle-testen';
import { geodatenQuellenAbfragen } from '../../core/api/generiert/fn/plattform-administration/geodaten-quellen-abfragen';
import { geodatenQuellenAendern } from '../../core/api/generiert/fn/plattform-administration/geodaten-quellen-aendern';
import { geodatenStatistikAbfragen } from '../../core/api/generiert/fn/plattform-administration/geodaten-statistik-abfragen';
import { geodatenStatistikZuruecksetzen } from '../../core/api/generiert/fn/plattform-administration/geodaten-statistik-zuruecksetzen';
import { QuellentestDto } from '../../core/api/generiert/models/quellentest-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';

interface Entwurf {
  reihenfolge: string[];
  postGisAn: boolean;
  postGisApiAn: boolean;
  overpassAn: boolean;
  server: string;
  overpassAus: string[];
  cacheMinuten: number;
}

/** Geodaten-Quellen der Plattform (KA-15): Reihenfolge, Ein/Aus, Overpass-Server, Zwischenspeicher, Test und Statistik. */
@Component({
  selector: 'sw-geodaten-quellen',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('geodaten.titel') }}</h2>
      <p class="hinweis">{{ t('geodaten.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="geodaten-meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (quellen.error()) {
        <sw-meldung>{{ t(fehler(quellen.error())) }}</sw-meldung>
      }
      @if (quellen.value(); as q) {
        @if (entwurf(); as e) {
          <sw-karte>
            <form swAenderungen (ngSubmit)="speichern(e)" data-test="geodaten-form">
              <div class="tabelle">
                <table class="liste">
                  <tbody>
                    @for (s of e.reihenfolge; track s; let erst = $first; let letzt = $last) {
                      <tr>
                        <td>
                          <input
                            type="checkbox"
                            [id]="'quelle-' + s"
                            [checked]="an(e, s)"
                            [disabled]="
                              s !== 'overpass' &&
                              !(s === 'postgis' ? q.postGis : q.postGisApi).eingerichtet
                            "
                            (change)="setzen(e, s, $any($event.target).checked)"
                          />
                          <label [for]="'quelle-' + s">{{ t('geodaten.quelle.' + s) }}</label>
                          @if (s === 'postgis' || s === 'pgapi') {
                            @let db = s === 'postgis' ? q.postGis : q.postGisApi;
                            <small class="hinweis">
                              @if (db.eingerichtet) {
                                <span translate="no">{{ db.ziel }}</span> · {{ db.wege }} ·
                                {{ db.objekte }}
                              } @else {
                                {{ t('geodaten.nicht_eingerichtet') }}
                              }
                            </small>
                          }
                        </td>
                        <td class="knoepfe">
                          <button
                            type="button"
                            [disabled]="erst"
                            [attr.aria-label]="t('standorte.hoch')"
                            (click)="reihen(e, s, -1)"
                          >
                            ↑
                          </button>
                          <button
                            type="button"
                            [disabled]="letzt"
                            [attr.aria-label]="t('standorte.runter')"
                            (click)="reihen(e, s, 1)"
                          >
                            ↓
                          </button>
                          @if (s !== 'overpass') {
                            <button
                              type="button"
                              [disabled]="
                                aktion.laeuft() ||
                                !(s === 'postgis' ? q.postGis : q.postGisApi).eingerichtet
                              "
                              (click)="testen(s)"
                              [attr.data-test]="'test-' + s"
                            >
                              {{ t('geodaten.testen') }}
                            </button>
                          }
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              @if (test(); as r) {
                <sw-meldung [art]="r.ok ? 'erfolg' : 'fehler'" data-test="test-ergebnis">
                  {{
                    r.ok
                      ? t('geodaten.test_ok', { wege: r.wege, ms: r.ms })
                      : t('geodaten.test_fehler', { fehler: r.fehler ?? '' })
                  }}
                  @if (r.hinweis) {
                    <br /><span translate="no">{{ r.hinweis }}</span>
                  }
                </sw-meldung>
              }
              <label class="feld">
                {{ t('geodaten.server') }}
                <textarea name="server" rows="4" [(ngModel)]="e.server"></textarea>
                <small class="hinweis">{{ t('geodaten.server_hinweis') }}</small>
              </label>
              <fieldset>
                <legend>{{ t('geodaten.server_aktiv') }}</legend>
                @for (s of zeilen(e.server); track s) {
                  <label class="feld zeile">
                    <input
                      type="checkbox"
                      [name]="'aus' + s"
                      [ngModel]="!e.overpassAus.includes(s)"
                      (ngModelChange)="ausUmschalten(e, s, !$event)"
                    />
                    <span translate="no">{{ s }}</span>
                  </label>
                }
              </fieldset>
              <label class="feld">
                {{ t('geodaten.cache') }}
                <input
                  name="cache"
                  type="number"
                  min="0"
                  max="10080"
                  [(ngModel)]="e.cacheMinuten"
                />
              </label>
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
            </form>
          </sw-karte>
        }
      }

      <div class="knoepfe">
        <h3>{{ t('geodaten.statistik') }}</h3>
        <button type="button" [disabled]="aktion.laeuft()" (click)="zuruecksetzen()">
          {{ t('geodaten.zuruecksetzen') }}
        </button>
      </div>
      @if (statistik.value(); as st) {
        @if (st.seit) {
          <p class="hinweis">{{ t('geodaten.seit', { zeit: st.seit | date: 'short' }) }}</p>
        }
        <div class="tabelle">
          <table class="liste" data-test="geodaten-statistik">
            <thead>
              <tr>
                <th>{{ t('geodaten.adresse') }}</th>
                <th>{{ t('geodaten.herkunft') }}</th>
                <th>{{ t('geodaten.nutzungen') }}</th>
                <th>{{ t('geodaten.erfolge') }}</th>
                <th>{{ t('geodaten.fehler') }}</th>
                <th>{{ t('geodaten.mittel') }}</th>
              </tr>
            </thead>
            <tbody>
              @for (z of st.zeilen; track z.adresse + z.herkunft) {
                <tr>
                  <td translate="no">{{ z.adresse }}</td>
                  <td>{{ t('geodaten.von.' + z.herkunft) }}</td>
                  <td>{{ z.nutzungen }}</td>
                  <td>{{ z.erfolge }}</td>
                  <td [title]="z.fehlertext ?? ''">{{ z.fehler }}</td>
                  <td>{{ z.mittelMs ?? '–' }}</td>
                </tr>
              } @empty {
                <tr>
                  <td class="hinweis" colspan="6">{{ t('geodaten.keine_statistik') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GeodatenQuellen {
  private readonly api = inject(Api);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;

  protected readonly quellen = resource({
    loader: () => this.api.invoke(geodatenQuellenAbfragen),
  });
  protected readonly statistik = resource({
    loader: () => this.api.invoke(geodatenStatistikAbfragen),
  });
  protected readonly entwurf = signal<Entwurf | null>(null);
  protected readonly test = signal<QuellentestDto | null>(null);

  constructor() {
    effect(() => {
      const q = this.quellen.value();
      if (q) {
        this.entwurf.set({
          reihenfolge: [...q.reihenfolge],
          postGisAn: q.postGis.an,
          postGisApiAn: q.postGisApi.an,
          overpassAn: q.overpass.an,
          server: q.overpass.server.join('\n'),
          overpassAus: [...q.overpass.aus],
          cacheMinuten: Number(q.cacheMinuten),
        });
      }
    });
  }

  protected zeilen(text: string): string[] {
    return text
      .split('\n')
      .map((z) => z.trim())
      .filter(Boolean);
  }

  protected an(e: Entwurf, s: string): boolean {
    return s === 'postgis' ? e.postGisAn : s === 'pgapi' ? e.postGisApiAn : e.overpassAn;
  }

  protected setzen(e: Entwurf, s: string, an: boolean): void {
    if (s === 'postgis') {
      e.postGisAn = an;
    } else if (s === 'pgapi') {
      e.postGisApiAn = an;
    } else {
      e.overpassAn = an;
    }
  }

  protected ausUmschalten(e: Entwurf, s: string, aus: boolean): void {
    e.overpassAus = aus ? [...e.overpassAus, s] : e.overpassAus.filter((x) => x !== s);
  }

  protected reihen(e: Entwurf, s: string, richtung: number): void {
    const i = e.reihenfolge.indexOf(s);
    const j = i + richtung;
    if (j < 0 || j >= e.reihenfolge.length) {
      return;
    }
    const neu = [...e.reihenfolge];
    [neu[i], neu[j]] = [neu[j], neu[i]];
    this.entwurf.set({ ...e, reihenfolge: neu });
  }

  protected async speichern(e: Entwurf): Promise<void> {
    const server = this.zeilen(e.server);
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(geodatenQuellenAendern, {
        body: {
          reihenfolge: e.reihenfolge,
          postGisAn: e.postGisAn,
          postGisApiAn: e.postGisApiAn,
          overpassAn: e.overpassAn,
          overpassServer: server,
          overpassAus: e.overpassAus.filter((s) => server.includes(s)),
          cacheMinuten: Number(e.cacheMinuten),
        },
      }),
    );
    if (ok) {
      this.quellen.reload();
    }
  }

  protected async testen(quelle: string): Promise<void> {
    this.test.set(null);
    // Ohne Punkt fragt der Server 5 km um Bern ab.
    await this.aktion.ausfuehren(null, async () =>
      this.test.set(
        await this.api.invoke(geodatenQuelleTesten, {
          quelle,
          body: { breite: null, laenge: null },
        }),
      ),
    );
    this.statistik.reload();
  }

  protected async zuruecksetzen(): Promise<void> {
    const ok = await this.aktion.ausfuehren('geodaten.zurueckgesetzt', () =>
      this.api.invoke(geodatenStatistikZuruecksetzen),
    );
    if (ok) {
      this.statistik.reload();
    }
  }
}
