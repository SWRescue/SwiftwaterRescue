import { DatePipe } from '@angular/common';
import { HttpClient, HttpResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { Api } from '../../core/api/generiert/api';
import { ApiConfiguration } from '../../core/api/generiert/api-configuration';
import { personenAbfragen } from '../../core/api/generiert/fn/organisation/personen-abfragen';
import { datenschutzverlaufAbfragen } from '../../core/api/generiert/fn/verwaltung/datenschutzverlauf-abfragen';
import { Aktion } from '../../shared/aktion/aktion';
import { fehlerSchluessel } from '../../core/fehler';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { speichern } from '../dokumente/dateien';
import { OrganisationKontext } from '../organisation/organisation-kontext';

export type Format = 'pdf' | 'zip';

/** Dateiname aus «Content-Disposition», sonst der Ersatz. */
export function dateiname(kopf: string | null, ersatz: string): string {
  const treffer = /filename\*=UTF-8''([^;]+)|filename="?([^";]+)"?/i.exec(kopf ?? '');
  const name = treffer ? decodeURIComponent(treffer[1] ?? treffer[2]) : '';
  return /^[\w.-]+$/.test(name) ? name : ersatz;
}

/**
 * Verwaltung «Datenschutz»: Datenschutzauszug je Person (RC-07, Recht «dsar»), Datenexport der Organisation
 * (RC-08, Recht «dsar_org») und Verlauf (RC-09).
 */
@Component({
  selector: 'sw-datenschutz-verwaltung',
  imports: [TranslocoDirective, FormsModule, DatePipe, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('datenschutz.titel') }}</h2>
      <p class="hinweis">{{ t('datenschutz.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }

      @if (darfAuszug()) {
        <sw-karte>
          <h3>{{ t('datenschutz.auszug') }}</h3>
          <p class="hinweis">{{ t('datenschutz.auszug_hinweis') }}</p>
          <label class="feld">
            {{ t('datenschutz.person') }}
            <select name="person" [(ngModel)]="person" data-test="person">
              <option value="">–</option>
              @for (p of personen(); track p.kontoId) {
                <option [value]="p.kontoId" translate="no">
                  {{ p.name }} ({{ p.anmeldename }})
                </option>
              }
            </select>
          </label>
          <div class="knoepfe">
            @for (f of formate; track f) {
              <button
                type="button"
                [disabled]="!person() || aktion.laeuft()"
                (click)="auszug(f)"
                [attr.data-test]="'auszug-' + f"
              >
                {{ t('datenschutz.format_' + f) }}
              </button>
            }
          </div>
        </sw-karte>
      }

      @if (darfExport()) {
        <sw-karte>
          <h3>{{ t('datenschutz.export') }}</h3>
          <p class="hinweis">{{ t('datenschutz.export_hinweis') }}</p>
          <label class="haken">
            <input type="checkbox" name="dateien" [(ngModel)]="dateien" data-test="dateien" />
            {{ t('datenschutz.dateien') }}
          </label>
          <div class="knoepfe">
            <button
              type="button"
              [disabled]="aktion.laeuft()"
              (click)="exportieren('zip')"
              data-test="export-zip"
            >
              {{ t('datenschutz.export_zip') }}
            </button>
            <button
              type="button"
              [disabled]="aktion.laeuft()"
              (click)="exportieren('pdf')"
              data-test="export-pdf"
            >
              {{ t('datenschutz.export_pdf') }}
            </button>
          </div>
        </sw-karte>
      }

      <sw-karte>
        <h3>{{ t('datenschutz.verlauf') }}</h3>
        @if (verlauf.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        @if (verlauf.value(); as liste) {
          @if (liste.length === 0) {
            <p class="hinweis">{{ t('datenschutz.verlauf_leer') }}</p>
          } @else {
            <table class="liste" data-test="verlauf">
              <thead>
                <tr>
                  <th>{{ t('datenschutz.zeit') }}</th>
                  <th>{{ t('datenschutz.art') }}</th>
                  <th>{{ t('datenschutz.betroffen') }}</th>
                  <th>{{ t('datenschutz.format') }}</th>
                  <th>{{ t('datenschutz.erstellt_von') }}</th>
                </tr>
              </thead>
              <tbody>
                @for (v of liste; track v.id) {
                  <tr>
                    <td>{{ v.zeit | date: 'dd.MM.yyyy HH:mm' }}</td>
                    <td>{{ t('datenschutz.art_' + v.art) }}</td>
                    <td translate="no">{{ v.betroffenName ?? '' }}</td>
                    <td>
                      {{ v.format.toUpperCase() }}
                      @if (v.dateien && v.art === 'organisation') {
                        ({{ t('datenschutz.mit_dateien') }})
                      }
                    </td>
                    <td translate="no">{{ v.erstelltVonName ?? '' }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
        }
      </sw-karte>
    </section>
  `,
  styles: `
    .knoepfe {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
      margin-top: 0.5rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DatenschutzVerwaltung {
  private readonly api = inject(Api);
  private readonly http = inject(HttpClient);
  private readonly konfiguration = inject(ApiConfiguration);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly formate: Format[] = ['pdf', 'zip'];
  protected readonly darfAuszug = this.kontext.darf('dsar');
  protected readonly darfExport = this.kontext.darf('dsar_org');
  protected readonly person = signal('');
  protected readonly dateien = signal(false);

  private readonly alle = resource({
    params: () => (this.darfAuszug() ? this.kontext.kennung() || undefined : undefined),
    loader: ({ params: mandant }) => this.api.invoke(personenAbfragen, { mandant }),
  });
  protected readonly personen = computed(() =>
    [...(this.alle.value() ?? [])].sort((a, b) => a.name.localeCompare(b.name)),
  );

  protected readonly verlauf = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(datenschutzverlaufAbfragen, { mandant }),
  });

  protected async auszug(format: Format): Promise<void> {
    const id = this.person();
    if (!id) {
      return;
    }
    await this.laden(`verwaltung/datenschutz/personen/${id}/auszug?format=${format}`, format);
  }

  protected async exportieren(format: Format): Promise<void> {
    const dateien = format === 'zip' && this.dateien();
    await this.laden(`verwaltung/datenschutz/export?format=${format}&dateien=${dateien}`, format);
  }

  private async laden(pfad: string, format: Format): Promise<void> {
    const mandant = encodeURIComponent(this.kontext.kennung());
    await this.aktion.ausfuehren('datenschutz.erstellt', async () => {
      const antwort: HttpResponse<Blob> = await firstValueFrom(
        this.http.post(`${this.konfiguration.rootUrl}/api/t/${mandant}/${pfad}`, null, {
          responseType: 'blob',
          observe: 'response',
        }),
      );
      const ersatz = `datenschutz.${format}`;
      speichern(
        antwort.body ?? new Blob(),
        dateiname(antwort.headers.get('Content-Disposition'), ersatz),
        false,
      );
    });
    this.verlauf.reload();
  }
}
