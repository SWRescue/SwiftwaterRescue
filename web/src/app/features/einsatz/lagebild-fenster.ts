import { HttpClient, HttpResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { firstValueFrom } from 'rxjs';
import { ApiConfiguration } from '../../core/api/generiert/api-configuration';
import { LagebildPdfAnfrage } from '../../core/api/generiert/models/lagebild-pdf-anfrage';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { dateiname } from '../datenschutz/datenschutz-verwaltung';
import { speichern } from '../dokumente/dateien';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Punkte als [Breite, Länge]. */
export type Linienzug = number[][];

/**
 * Seitenfenster «Lagebild» der Lagekarte (LO-21, nur Einsatzleitung, Funktion «sitrep»): PDF für die Übergabe an
 * Partner mit dem ganzen Einsatzgebiet oder der aktuellen Ansicht, wahlweise anonym. Das Suchgebiet berechnet das
 * Gerät und schickt es mit; den Rest liest der Server.
 */
@Component({
  selector: 'sw-lagebild-fenster',
  imports: [TranslocoDirective, FormsModule, Meldung],
  template: `
    <div *transloco="let t" data-test="lagebild">
      <p class="hinweis">{{ t('lagebild.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="lagebild-meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      <fieldset class="feld">
        <legend>{{ t('lagebild.ausschnitt') }}</legend>
        <label>
          <input type="radio" name="ausschnitt" [value]="false" [(ngModel)]="nurAnsicht" />
          {{ t('lagebild.gebiet') }}
        </label>
        <label>
          <input
            type="radio"
            name="ausschnitt"
            [value]="true"
            [(ngModel)]="nurAnsicht"
            data-test="lagebild-ansicht"
          />
          {{ t('lagebild.ansicht') }}
        </label>
      </fieldset>
      <label class="feld">
        <input type="checkbox" [(ngModel)]="anonym" data-test="lagebild-anonym" />
        {{ t('lagebild.anonym') }}
      </label>
      <p class="knoepfe">
        <button
          type="button"
          class="primaer"
          [disabled]="aktion.laeuft()"
          (click)="erstellen()"
          data-test="lagebild-erstellen"
        >
          {{ t('lagebild.erstellen') }}
        </button>
      </p>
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
export class LagebildFenster {
  private readonly http = inject(HttpClient);
  private readonly konfiguration = inject(ApiConfiguration);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly aktion = new Aktion();

  readonly einsatzId = input.required<string>();
  /** Linienzüge des Suchgebiets. */
  readonly suchgebiet = input<Linienzug[]>([]);
  /** Aktuelle Kartenansicht [Süd, West, Nord, Ost] oder null. */
  readonly ansicht = input<() => number[] | null>(() => null);

  protected readonly nurAnsicht = signal(false);
  protected readonly anonym = signal(false);

  protected async erstellen(): Promise<void> {
    const mandant = encodeURIComponent(this.kontext.kennung());
    const daten: LagebildPdfAnfrage = {
      anonym: this.anonym(),
      sprache: this.transloco.getActiveLang(),
      ausschnitt: this.nurAnsicht() ? this.ansicht()() : null,
      suchgebiet: this.suchgebiet(),
    };
    await this.aktion.ausfuehren('lagebild.erstellt', async () => {
      const antwort: HttpResponse<Blob> = await firstValueFrom(
        this.http.post(
          `${this.konfiguration.rootUrl}/api/t/${mandant}/einsaetze/${encodeURIComponent(this.einsatzId())}/lagebild/pdf`,
          daten,
          { responseType: 'blob', observe: 'response' },
        ),
      );
      speichern(
        antwort.body ?? new Blob(),
        dateiname(antwort.headers.get('Content-Disposition'), 'lagebild.pdf'),
        false,
      );
    });
  }
}
