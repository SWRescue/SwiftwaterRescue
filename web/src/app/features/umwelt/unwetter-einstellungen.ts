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
import { unwettereinstellungenAbfragen } from '../../core/api/generiert/fn/sicherheit-verwaltung/unwettereinstellungen-abfragen';
import { unwettereinstellungenAendern } from '../../core/api/generiert/fn/sicherheit-verwaltung/unwettereinstellungen-aendern';
import { unwetterstandAbfragen } from '../../core/api/generiert/fn/sicherheit-verwaltung/unwetterstand-abfragen';
import { UnwettereinstellungenDto } from '../../core/api/generiert/models/unwettereinstellungen-dto';
import { UnwetterstandDto } from '../../core/api/generiert/models/unwetterstand-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { UNWETTER_TYPEN } from './unwetter';

/** Einstellungen der Unwetterwarnungen (UW-07, UW-08) mit Stand und Test der Quelle (UW-03). */
@Component({
  selector: 'sw-unwetter-einstellungen',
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
    <ng-container *transloco="let t">
      <sw-karte [titel]="t('unwetter.verwaltung.titel')" data-test="unwetter-einstellungen">
        @if (aktion.meldung(); as m) {
          <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
        }
        @if (daten.error()) {
          <sw-meldung>{{ t(fehler(daten.error())) }}</sw-meldung>
        }
        @if (entwurf(); as e) {
          <form swAenderungen (ngSubmit)="speichern(e)" data-test="unwetter-form">
            <p class="hinweis">{{ t('unwetter.verwaltung.hinweis') }}</p>
            <fieldset>
              <legend>{{ t('unwetter.verwaltung.typen') }}</legend>
              @for (ty of typen; track ty) {
                <label class="zeile">
                  <input
                    type="checkbox"
                    [name]="'typ' + ty"
                    [ngModel]="e.typen.includes(ty)"
                    (ngModelChange)="typ(e, ty, $event)"
                  />
                  {{ t('unwetter.typ.' + ty) }}
                </label>
              }
            </fieldset>
            <label class="feld">
              {{ t('unwetter.verwaltung.mindeststufe') }}
              <select name="mindeststufe" [(ngModel)]="e.mindeststufe">
                @for (s of [2, 3, 4, 5]; track s) {
                  <option [ngValue]="s">{{ s }} – {{ t('unwetter.stufe.' + s) }}</option>
                }
              </select>
            </label>
            <label class="zeile">
              <input type="checkbox" name="ohneEinsatz" [(ngModel)]="e.ohneEinsatz" />
              {{ t('unwetter.verwaltung.ohne_einsatz') }}
            </label>
            <label class="zeile">
              <input type="checkbox" name="melden" [(ngModel)]="e.melden" />
              {{ t('unwetter.verwaltung.melden') }}
            </label>
            <label class="feld">
              {{ t('unwetter.verwaltung.umkreis') }}
              <input
                type="number"
                name="umkreis"
                min="0"
                max="30"
                step="1"
                inputmode="numeric"
                [(ngModel)]="e.umkreisKm"
              />
              <small class="hinweis">{{ t('unwetter.verwaltung.umkreis_hinweis') }}</small>
            </label>
            <p class="hinweis">
              {{ t('unwetter.verwaltung.quelle') }}
              <a
                href="https://meteoalarm.org/en/live/page/redistribution-of-data"
                target="_blank"
                rel="noopener"
                >{{ t('unwetter.verwaltung.bedingungen') }}</a
              >
            </p>
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button
                type="button"
                data-test="unwetter-test"
                [disabled]="pruefen()"
                (click)="testen()"
              >
                {{ t('unwetter.verwaltung.testen') }}
              </button>
            </div>
          </form>
        }
        @if (stand(); as s) {
          <dl class="stand" data-test="unwetter-stand">
            <dt>{{ t('unwetter.verwaltung.status') }}</dt>
            <dd>
              {{ s.erreichbar ? t('unwetter.verwaltung.ok') : t('unwetter.nicht_erreichbar') }}
              @if (s.fehler) {
                <span translate="no">({{ s.fehler }})</span>
              }
            </dd>
            <dt>{{ t('unwetter.verwaltung.warnungen') }}</dt>
            <dd>{{ t('unwetter.verwaltung.anzahl', { alle: s.alle, angezeigt: s.angezeigt }) }}</dd>
            @if (s.abgerufen) {
              <dt>{{ t('unwetter.verwaltung.abgerufen') }}</dt>
              <dd>{{ s.abgerufen | date: 'dd.MM.yyyy HH:mm' }}</dd>
            }
            @if (s.versucht) {
              <dt>{{ t('unwetter.verwaltung.versucht') }}</dt>
              <dd>{{ s.versucht | date: 'dd.MM.yyyy HH:mm' }} · {{ s.millisekunden }} ms</dd>
            }
            @if (s.beispiel) {
              <dt>{{ t('unwetter.verwaltung.beispiel') }}</dt>
              <dd translate="no">{{ s.beispiel }}</dd>
            }
          </dl>
        }
      </sw-karte>
    </ng-container>
  `,
  styles: `
    .stand {
      display: grid;
      grid-template-columns: auto 1fr;
      gap: 0.2rem 0.8rem;
      margin-top: 0.8rem;
    }
    .stand dt {
      font-weight: 600;
    }
    .stand dd {
      margin: 0;
    }
    .knoepfe {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UnwetterEinstellungen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly typen = UNWETTER_TYPEN;
  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(unwettereinstellungenAbfragen, { mandant }),
  });
  protected readonly entwurf = signal<UnwettereinstellungenDto | null>(null);
  protected readonly stand = signal<UnwetterstandDto | null>(null);
  protected readonly pruefen = signal(false);

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.entwurf.set({ ...d, typen: [...d.typen] });
      }
    });
    effect(() => {
      if (this.kontext.kennung()) {
        void this.standLaden(false);
      }
    });
  }

  protected typ(e: UnwettereinstellungenDto, typ: string, an: boolean): void {
    e.typen = an ? [...new Set([...e.typen, typ])] : e.typen.filter((x) => x !== typ);
  }

  protected async speichern(e: UnwettereinstellungenDto): Promise<void> {
    const body: UnwettereinstellungenDto = {
      ...e,
      mindeststufe: Number(e.mindeststufe),
      umkreisKm: Number(e.umkreisKm) || 0,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(unwettereinstellungenAendern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
      void this.standLaden(false);
    }
  }

  /** Quelle sofort abrufen und Ergebnis zeigen (UW-03). */
  protected async testen(): Promise<void> {
    this.pruefen.set(true);
    try {
      await this.standLaden(true);
    } finally {
      this.pruefen.set(false);
    }
  }

  private async standLaden(frisch: boolean): Promise<void> {
    try {
      this.stand.set(
        await this.api.invoke(unwetterstandAbfragen, { mandant: this.kontext.kennung(), frisch }),
      );
    } catch {
      this.stand.set(null);
    }
  }
}
