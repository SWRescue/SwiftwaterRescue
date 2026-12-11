import { DatePipe } from '@angular/common';
import { HttpClient, HttpResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { Api } from '../../core/api/generiert/api';
import { ApiConfiguration } from '../../core/api/generiert/api-configuration';
import { einsatzarchivInfoAbfragen } from '../../core/api/generiert/fn/verwaltung/einsatzarchiv-info-abfragen';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { dateiname } from '../datenschutz/datenschutz-verwaltung';
import { speichern } from '../dokumente/dateien';
import { OrganisationKontext } from '../organisation/organisation-kontext';

export type Archivquelle = 'aktuell' | 'sicherung';

/**
 * Einsatzarchiv eines beendeten Einsatzes als ZIP (LO-22, Recht «archive»): Quelle aktueller Stand oder Sicherung
 * vor dem Anonymisieren, wahlweise anonym; der aktuelle Stand eines anonymisierten Einsatzes immer anonym.
 */
@Component({
  selector: 'sw-einsatzarchiv',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung],
  template: `
    <div *transloco="let t" data-test="archiv">
      <h3>{{ t('archiv.titel') }}</h3>
      <p class="hinweis">{{ t('archiv.hinweis') }}</p>
      @if (info.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="archiv-meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (info.hasValue()) {
        @let i = info.value();
        <fieldset class="feld">
          <legend>{{ t('archiv.quelle') }}</legend>
          <label>
            <input
              type="radio"
              name="quelle"
              value="aktuell"
              [ngModel]="quelle()"
              (ngModelChange)="quelle.set($event)"
              data-test="archiv-aktuell"
            />
            {{ t('archiv.aktuell') }}
          </label>
          <label>
            <input
              type="radio"
              name="quelle"
              value="sicherung"
              [disabled]="!i.sicherung"
              [ngModel]="quelle()"
              (ngModelChange)="quelle.set($event)"
              data-test="archiv-sicherung"
            />
            @if (i.sicherung) {
              {{ t('archiv.sicherung', { datum: (i.sicherung | date: 'dd.MM.yyyy HH:mm') }) }}
            } @else {
              {{ t('archiv.keine_sicherung') }}
            }
          </label>
        </fieldset>
        <label class="feld">
          <input
            type="checkbox"
            name="anonym"
            [disabled]="immerAnonym()"
            [ngModel]="anonym() || immerAnonym()"
            (ngModelChange)="anonym.set($event)"
            data-test="archiv-anonym"
          />
          {{ t('archiv.anonym') }}
        </label>
        @if (immerAnonym()) {
          <p class="hinweis" data-test="archiv-immer-anonym">{{ t('archiv.immer_anonym') }}</p>
        }
        <p class="knoepfe">
          <button
            type="button"
            class="primaer"
            [disabled]="aktion.laeuft()"
            (click)="herunterladen()"
            data-test="archiv-laden"
          >
            {{ t('archiv.herunterladen') }}
          </button>
          <button type="button" (click)="geschlossen.emit()" data-test="archiv-schliessen">
            {{ t('archiv.schliessen') }}
          </button>
        </p>
      }
    </div>
  `,
  styles: `
    fieldset {
      border: none;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Einsatzarchiv {
  private readonly api = inject(Api);
  private readonly http = inject(HttpClient);
  private readonly konfiguration = inject(ApiConfiguration);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly fehler = fehlerSchluessel;
  protected readonly aktion = new Aktion();

  readonly einsatzId = input.required<string>();
  readonly geschlossen = output();

  protected readonly quelle = signal<Archivquelle>('aktuell');
  protected readonly anonym = signal(false);

  protected readonly info = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      return mandant ? { mandant, einsatzId: this.einsatzId() } : undefined;
    },
    loader: ({ params }) => this.api.invoke(einsatzarchivInfoAbfragen, params),
  });

  /** Der aktuelle Stand eines anonymisierten Einsatzes ist nur anonym erhältlich. */
  protected readonly immerAnonym = computed(
    () => this.quelle() === 'aktuell' && this.info.hasValue() && !!this.info.value()?.anonymisiert,
  );

  protected async herunterladen(): Promise<void> {
    const mandant = encodeURIComponent(this.kontext.kennung());
    const anonym = this.anonym() || this.immerAnonym();
    const sprache = encodeURIComponent(this.transloco.getActiveLang());
    const pfad = `verwaltung/einsaetze/${encodeURIComponent(this.einsatzId())}/archiv?quelle=${this.quelle()}&anonym=${anonym}&sprache=${sprache}`;
    await this.aktion.ausfuehren('archiv.erstellt', async () => {
      const antwort: HttpResponse<Blob> = await firstValueFrom(
        this.http.post(`${this.konfiguration.rootUrl}/api/t/${mandant}/${pfad}`, null, {
          responseType: 'blob',
          observe: 'response',
        }),
      );
      speichern(
        antwort.body ?? new Blob(),
        dateiname(antwort.headers.get('Content-Disposition'), 'einsatzarchiv.zip'),
        false,
      );
    });
  }
}
