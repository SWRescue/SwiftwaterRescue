import { AenderungenMelden, rueckfrage } from '../../shared/verwaltung/aenderungen';
import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { fliesseinstellungenAbfragen } from '../../core/api/generiert/fn/sicherheit-verwaltung/fliesseinstellungen-abfragen';
import { fliesseinstellungenAendern } from '../../core/api/generiert/fn/sicherheit-verwaltung/fliesseinstellungen-aendern';
import { kennlinieBerechnen } from '../../core/api/generiert/fn/sicherheit-verwaltung/kennlinie-berechnen';
import { kennlinieUebersteuern } from '../../core/api/generiert/fn/sicherheit-verwaltung/kennlinie-uebersteuern';
import { kennlinienAbfragen } from '../../core/api/generiert/fn/sicherheit-verwaltung/kennlinien-abfragen';
import { kennlinieAbfragen } from '../../core/api/generiert/fn/sicherheit/kennlinie-abfragen';
import { FliesseinstellungenDto } from '../../core/api/generiert/models/fliesseinstellungen-dto';
import { KennlinieDto } from '../../core/api/generiert/models/kennlinie-dto';
import { Einheiten } from '../../core/einheiten/einheiten';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Kennlinie } from './fliess';

/**
 * Verwaltung der Fliessgeschwindigkeit (PA-09 bis PA-12): Kennlinien der Stationen (berechnen, übersteuern,
 * zurücksetzen), Driftspanne und Meldungen.
 */
@Component({
  selector: 'sw-fliess-verwaltung',
  imports: [
    AenderungenMelden,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    DecimalPipe,
    Karte,
    Meldung,
    Kennlinie,
  ],
  template: `
    <ng-container *transloco="let t">
      <sw-karte [titel]="t('fliess.verwaltung.titel')" data-test="fliess-verwaltung">
        @if (aktion.meldung(); as m) {
          <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
        }
        @if (einstellungen.error() || kennlinien.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        @if (entwurf(); as e) {
          <form swAenderungen (ngSubmit)="speichern(e)" data-test="fliess-form">
            <p class="hinweis">{{ t('fliess.verwaltung.hinweis') }}</p>
            <h3>{{ t('fliess.verwaltung.drift') }}</h3>
            <div class="raster">
              <label class="feld">
                {{ t('fliess.verwaltung.drift_tief') }}
                <input
                  type="number"
                  name="driftTief"
                  min="0.5"
                  max="1"
                  step="0.05"
                  [(ngModel)]="e.driftTief"
                />
              </label>
              <label class="feld">
                {{ t('fliess.verwaltung.drift_hoch') }}
                <input
                  type="number"
                  name="driftHoch"
                  min="0.6"
                  max="1.2"
                  step="0.05"
                  [(ngModel)]="e.driftHoch"
                />
              </label>
              <label class="feld">
                {{ t('fliess.verwaltung.marge') }}
                <input
                  type="number"
                  name="marge"
                  min="0"
                  max="100"
                  step="5"
                  [(ngModel)]="e.margeProzent"
                />
              </label>
            </div>
            <h3>{{ t('fliess.verwaltung.meldungen') }}</h3>
            <p class="hinweis">{{ t('fliess.verwaltung.meldungen_text') }}</p>
            <div class="raster">
              <label class="feld">
                {{ t('fliess.verwaltung.abweichung') }}
                <input
                  type="number"
                  name="abweichung"
                  min="5"
                  max="100"
                  step="5"
                  [(ngModel)]="e.abweichungProzent"
                />
              </label>
              <label class="feld">
                {{ t('fliess.verwaltung.mindest') }}
                <input
                  type="number"
                  name="mindest"
                  min="0.2"
                  max="5"
                  step="0.1"
                  [(ngModel)]="e.mindestKmh"
                />
              </label>
              <label class="feld">
                {{ t('fliess.verwaltung.horizont') }}
                <input
                  type="number"
                  name="horizont"
                  min="1"
                  max="48"
                  step="1"
                  [(ngModel)]="e.horizontH"
                />
              </label>
              <label class="feld">
                {{ t('fliess.verwaltung.abfluss') }}
                <input
                  type="number"
                  name="abfluss"
                  min="5"
                  max="100"
                  step="5"
                  [(ngModel)]="e.abflussProzent"
                />
              </label>
            </div>
            <label class="zeile">
              <input type="checkbox" name="gefahrenstufe" [(ngModel)]="e.gefahrenstufe" />
              {{ t('fliess.verwaltung.gefahrenstufe') }}
            </label>
            <label class="zeile">
              <input type="checkbox" name="neueVorhersage" [(ngModel)]="e.neueVorhersage" />
              {{ t('fliess.verwaltung.neue_vorhersage') }}
            </label>
            <label class="zeile">
              <input type="checkbox" name="alle" [(ngModel)]="e.alle" />
              {{ t('fliess.verwaltung.alle') }}
            </label>
            <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
              {{ t('allgemein.speichern') }}
            </button>
          </form>
        }

        <h3>{{ t('fliess.verwaltung.kennlinien') }}</h3>
        <p class="hinweis">{{ t('fliess.verwaltung.kennlinien_text') }}</p>
        <form class="zeile" (ngSubmit)="oeffnen(neueStation)" data-test="kennlinie-station">
          <label class="feld">
            {{ t('fliess.verwaltung.station') }}
            <input
              name="station"
              inputmode="numeric"
              pattern="[0-9A-Za-z]{1,12}"
              [(ngModel)]="neueStation"
            />
          </label>
          <button type="submit" [disabled]="!neueStation || aktion.laeuft()">
            {{ t('fliess.verwaltung.anzeigen') }}
          </button>
        </form>
        <ul class="liste" data-test="kennlinien">
          @for (k of kennlinien.value() ?? []; track k.stationId) {
            <li>
              <button class="link" (click)="oeffnen(k.stationId)">
                <b translate="no">{{ k.gewaesser }}, {{ k.name }}</b>
                <small translate="no"> ({{ k.stationId }})</small>
              </button>
              <span>
                {{ t('fliess.quelle.' + k.quelle) }}
                @if (k.a !== null && k.m !== null) {
                  <span translate="no">
                    · v = {{ +k.a | number: '1.3-3' }}·Q<sup>{{
                      +k.m | number: '1.3-3'
                    }}</sup></span
                  >
                }
                @if (k.manuell) {
                  · {{ t('kennlinie.manuell') }}
                }
              </span>
              <small>
                {{ k.aktualisiert | date: 'short' }}
                @if (k.meldung) {
                  · {{ t('kennlinie.meldung.' + k.meldung) }}
                }
              </small>
            </li>
          } @empty {
            <li>{{ t('fliess.verwaltung.keine') }}</li>
          }
        </ul>

        @if (gewaehlt(); as k) {
          <section class="detail" data-test="kennlinie-detail">
            <sw-kennlinie [kennlinie]="k" [einheit]="einheiten.einheit()" />
            <h4>{{ t('fliess.verwaltung.uebersteuern') }}</h4>
            <p class="hinweis">{{ t('fliess.verwaltung.uebersteuern_text') }}</p>
            <div class="raster">
              <label class="feld">
                a
                <input type="number" name="a" min="0.01" max="5" step="0.001" [(ngModel)]="a" />
              </label>
              <label class="feld">
                m
                <input type="number" name="m" min="0.05" max="1" step="0.01" [(ngModel)]="m" />
              </label>
            </div>
            <div class="knoepfe">
              <button
                class="haupt"
                data-test="kennlinie-uebersteuern"
                [disabled]="aktion.laeuft() || a === null || m === null"
                (click)="uebersteuern(k)"
              >
                {{ t('fliess.verwaltung.uebersteuern') }}
              </button>
              @if (k.manuell) {
                <button
                  data-test="kennlinie-zuruecksetzen"
                  [disabled]="aktion.laeuft()"
                  (click)="zuruecksetzen(k)"
                >
                  {{ t('fliess.verwaltung.zuruecksetzen') }}
                </button>
              }
              <button
                data-test="kennlinie-berechnen"
                [disabled]="aktion.laeuft()"
                (click)="berechnen(k)"
              >
                {{ t('fliess.verwaltung.berechnen') }}
              </button>
              <button (click)="gewaehlt.set(null)">{{ t('allgemein.schliessen') }}</button>
            </div>
          </section>
        }
      </sw-karte>
    </ng-container>
  `,
  styles: `
    .raster {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(11rem, 1fr));
      gap: 0.5rem;
    }
    .knoepfe {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
    }
    .detail {
      border-top: 1px solid var(--rand, #ccc);
      margin-top: 0.8rem;
      padding-top: 0.5rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FliessVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly einheiten = inject(Einheiten);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly einstellungen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(fliesseinstellungenAbfragen, { mandant }),
  });
  protected readonly kennlinien = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(kennlinienAbfragen, { mandant }),
  });
  protected readonly entwurf = signal<FliesseinstellungenDto | null>(null);
  protected readonly gewaehlt = signal<KennlinieDto | null>(null);
  protected neueStation = '';
  protected a: number | null = null;
  protected m: number | null = null;

  constructor() {
    effect(() => {
      const d = this.einstellungen.value();
      if (d) {
        this.entwurf.set({ ...d });
      }
    });
  }

  protected async speichern(e: FliesseinstellungenDto): Promise<void> {
    const body: FliesseinstellungenDto = {
      ...e,
      driftTief: Number(e.driftTief),
      driftHoch: Number(e.driftHoch),
      margeProzent: Number(e.margeProzent),
      abweichungProzent: Number(e.abweichungProzent),
      mindestKmh: Number(e.mindestKmh),
      horizontH: Number(e.horizontH),
      abflussProzent: Number(e.abflussProzent),
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(fliesseinstellungenAendern, { mandant: this.kontext.kennung(), body }),
      )
    ) {
      this.einstellungen.reload();
    }
  }

  protected async oeffnen(station: string): Promise<void> {
    const s = station.trim();
    if (!s) {
      return;
    }
    await this.aktion.ausfuehren(null, async () => {
      this.zeigen(
        await this.api.invoke(kennlinieAbfragen, { mandant: this.kontext.kennung(), station: s }),
      );
    });
  }

  protected async berechnen(k: KennlinieDto): Promise<void> {
    if (
      k.manuell &&
      !(await rueckfrage(
        this.transloco.translate('fliess.verwaltung.berechnen_frage'),
        this.transloco.translate('fliess.verwaltung.berechnen'),
        this.transloco.translate('allgemein.abbrechen'),
      ))
    ) {
      return;
    }
    await this.aktion.ausfuehren('fliess.verwaltung.berechnet', async () => {
      this.zeigen(
        await this.api.invoke(kennlinieBerechnen, {
          mandant: this.kontext.kennung(),
          station: k.stationId,
        }),
      );
    });
    this.kennlinien.reload();
  }

  protected async uebersteuern(k: KennlinieDto): Promise<void> {
    await this.aendern(k, Number(this.a), Number(this.m));
  }

  protected async zuruecksetzen(k: KennlinieDto): Promise<void> {
    await this.aendern(k, null, null);
  }

  private async aendern(k: KennlinieDto, a: number | null, m: number | null): Promise<void> {
    await this.aktion.ausfuehren('organisation.gespeichert', async () => {
      this.zeigen(
        await this.api.invoke(kennlinieUebersteuern, {
          mandant: this.kontext.kennung(),
          station: k.stationId,
          body: { a, m },
        }),
      );
    });
    this.kennlinien.reload();
  }

  private zeigen(k: KennlinieDto): void {
    this.gewaehlt.set(k);
    this.a = k.a === null ? null : Number(k.a);
    this.m = k.m === null ? null : Number(k.m);
  }
}
