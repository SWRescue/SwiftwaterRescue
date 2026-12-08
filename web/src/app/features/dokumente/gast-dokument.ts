import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  resource,
} from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { gastDokumentAbfragen } from '../../core/api/generiert/fn/dokumente/gast-dokument-abfragen';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { Sprachwahl } from '../../shared/sprachwahl/sprachwahl';
import { Dateien, sichererLink } from './dateien';

/**
 * Ein Dokument für Externe über einen Link aus dem Einsatz (DO-12): ohne Anmeldung, nur solange der Einsatz läuft
 * und die Freigabe gilt; Abrufe sind je Stunde begrenzt.
 */
@Component({
  selector: 'sw-gast-dokument',
  imports: [TranslocoDirective, Meldung, Sprachwahl],
  template: `
    <main *transloco="let t" class="seite">
      <sw-sprachwahl />
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (fehler(); as f) {
        <sw-meldung>{{ t(f) }}</sw-meldung>
      } @else if (dokument.value(); as d) {
        <h1 translate="no">{{ d.titel }}</h1>
        @if (d.beschreibung) {
          <p translate="no">{{ d.beschreibung }}</p>
        }
        @if (d.inhalt) {
          <div class="text" translate="no" data-test="gast-inhalt">{{ d.inhalt }}</div>
        }
        @if (link(d.url); as url) {
          <p>
            <a [href]="url" target="_blank" rel="noopener noreferrer" translate="no">{{ url }}</a>
          </p>
        }
        @if (d.art === 'datei') {
          <div class="knoepfe">
            @if (d.anzeigen) {
              <button type="button" class="primaer" (click)="oeffnen(d.dateiname, true)">
                {{ t('dokumente.anzeigen') }}
              </button>
            }
            @if (d.herunterladen) {
              <button type="button" (click)="oeffnen(d.dateiname, false)">
                {{ t('dokumente.herunterladen') }}
              </button>
            }
          </div>
          @if (!d.anzeigen && !d.herunterladen) {
            <p class="hinweis">{{ t('dokumente.nur_ansehen') }}</p>
          }
        }
        <p class="hinweis">{{ t('dokumente.gast_hinweis') }}</p>
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </main>
  `,
  styles: `
    .text {
      white-space: pre-wrap;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GastDokument {
  private readonly api = inject(Api);
  private readonly dateien = inject(Dateien);
  protected readonly aktion = new Aktion();
  protected readonly link = sichererLink;

  readonly mandant = input.required<string>();
  readonly token = input.required<string>();

  protected readonly dokument = resource({
    params: () => ({ mandant: this.mandant(), token: this.token() }),
    loader: ({ params }) => this.api.invoke(gastDokumentAbfragen, params),
  });
  protected readonly fehler = computed(() => {
    const e = this.dokument.error();
    return e ? fehlerSchluessel(e) : null;
  });

  protected async oeffnen(name: string | null, anzeigen: boolean): Promise<void> {
    await this.aktion.ausfuehren(null, () =>
      this.dateien.oeffnen(
        this.mandant(),
        `gast/dokumente/${encodeURIComponent(this.token())}/datei`,
        name ?? 'datei',
        anzeigen,
      ),
    );
  }
}
