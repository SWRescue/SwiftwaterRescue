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
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { richtlinieAbfragen } from '../../core/api/generiert/fn/organisation/richtlinie-abfragen';
import { richtlinieSpeichern } from '../../core/api/generiert/fn/organisation/richtlinie-speichern';
import { RichtlinieDto } from '../../core/api/generiert/models/richtlinie-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { OrganisationKontext } from './organisation-kontext';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';

/** Passwortregeln und Pflicht zum zweiten Faktor der Organisation (KO-08, KO-12). */
@Component({
  selector: 'sw-richtlinie',
  imports: [AenderungenMelden, Zahlbereich, TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <sw-karte *transloco="let t" [titel]="t('organisation.richtlinie')">
      <form swAenderungen (ngSubmit)="speichern()" data-test="richtlinie">
        @if (entwurf(); as r) {
          <label class="feld">
            {{ t('richtlinie.min_laenge') }}
            <input
              name="minLaenge"
              type="number"
              min="4"
              max="128"
              [(ngModel)]="r.minLaenge"
              required
            />
          </label>
          <label class="feld">
            {{ t('richtlinie.zeichenarten') }}
            <select name="zeichenarten" [(ngModel)]="r.zeichenarten">
              @for (anzahl of [0, 1, 2, 3, 4]; track anzahl) {
                <option [ngValue]="anzahl">
                  {{ anzahl === 0 ? t('richtlinie.keine_vorgabe') : anzahl }}
                </option>
              }
            </select>
          </label>
          <label class="feld zeile">
            <input name="nichtBenutzername" type="checkbox" [(ngModel)]="r.nichtBenutzername" />
            {{ t('richtlinie.nicht_benutzername') }}
          </label>
          <label class="feld zeile">
            <input name="keinHaeufiges" type="checkbox" [(ngModel)]="r.keinHaeufiges" />
            {{ t('richtlinie.kein_haeufiges') }}
          </label>
          <label class="feld zeile">
            <input name="beiAnmeldungPruefen" type="checkbox" [(ngModel)]="r.beiAnmeldungPruefen" />
            {{ t('richtlinie.bei_anmeldung_pruefen') }}
          </label>
          <label class="feld">
            {{ t('richtlinie.verbotene_begriffe') }}
            <textarea name="begriffe" rows="4" [(ngModel)]="begriffe" translate="no"></textarea>
            <span class="hinweis">{{ t('richtlinie.verbotene_begriffe_hinweis') }}</span>
          </label>
          <label class="feld zeile">
            <input name="zweiFaktorVerlangt" type="checkbox" [(ngModel)]="r.zweiFaktorVerlangt" />
            {{ t('richtlinie.zwei_faktor_verlangt') }}
          </label>
          <p class="hinweis">{{ t('richtlinie.zwei_faktor_hinweis') }}</p>
          <button class="haupt" type="submit" [disabled]="laeuft()">
            {{ t('allgemein.speichern') }}
          </button>
        } @else if (richtlinie.error()) {
          <sw-meldung>{{ t(fehler(richtlinie.error())) }}</sw-meldung>
        } @else {
          <p>{{ t('allgemein.laedt') }}</p>
        }
        @if (meldung(); as meldung) {
          <sw-meldung [art]="meldung.fehler ? 'fehler' : 'erfolg'" data-test="meldung">
            {{ t(meldung.text) }}
          </sw-meldung>
        }
      </form>
    </sw-karte>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Richtlinie {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);

  protected readonly richtlinie = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(richtlinieAbfragen, { mandant }),
  });
  protected readonly entwurf = signal<RichtlinieDto | null>(null);
  protected readonly begriffe = signal('');
  protected readonly meldung = signal<{ text: string; fehler: boolean } | null>(null);
  protected readonly laeuft = signal(false);
  protected readonly fehler = fehlerSchluessel;

  constructor() {
    effect(() => {
      const geladen = this.richtlinie.value();
      if (geladen) {
        this.uebernehmen(geladen);
      }
    });
  }

  protected async speichern(): Promise<void> {
    const entwurf = this.entwurf();
    if (!entwurf) {
      return;
    }
    this.laeuft.set(true);
    this.meldung.set(null);
    try {
      const gespeichert = await this.api.invoke(richtlinieSpeichern, {
        mandant: this.kontext.kennung(),
        body: {
          ...entwurf,
          minLaenge: Number(entwurf.minLaenge),
          zeichenarten: Number(entwurf.zeichenarten),
          verboteneBegriffe: this.begriffe()
            .split('\n')
            .map((b) => b.trim())
            .filter(Boolean),
        },
      });
      this.uebernehmen(gespeichert);
      this.meldung.set({ text: 'organisation.gespeichert', fehler: false });
    } catch (fehler) {
      this.meldung.set({ text: fehlerSchluessel(fehler), fehler: true });
    } finally {
      this.laeuft.set(false);
    }
  }

  private uebernehmen(richtlinie: RichtlinieDto): void {
    this.entwurf.set({ ...richtlinie });
    this.begriffe.set(richtlinie.verboteneBegriffe.join('\n'));
  }
}
