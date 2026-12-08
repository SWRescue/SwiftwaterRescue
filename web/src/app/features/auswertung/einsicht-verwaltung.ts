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
import { einsichtAbfragen } from '../../core/api/generiert/fn/einsatz/einsicht-abfragen';
import { einsichtSpeichern } from '../../core/api/generiert/fn/einsatz/einsicht-speichern';
import { EinsichtDto } from '../../core/api/generiert/models/einsicht-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

export const EINSICHT_ARTEN = ['aus', 'anonym', 'vollstaendig'] as const;
export const EINSICHT_KNOEPFE = ['log', 'replay', 'aar', 'aar_word', 'aar_pdf'] as const;

/** Knopf ein- oder ausschalten; die Reihenfolge folgt immer der festen Liste. */
export function knopfUmschalten(knoepfe: readonly string[], knopf: string, an: boolean): string[] {
  const neu = new Set(knoepfe);
  if (an) {
    neu.add(knopf);
  } else {
    neu.delete(knopf);
  }
  return EINSICHT_KNOEPFE.filter((k) => neu.has(k));
}

/** Einstellung «Meine Einsätze» (LO-04, LO-12); Recht «Einsicht einstellen». */
@Component({
  selector: 'sw-einsicht-verwaltung',
  imports: [TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('einsicht.titel') }}</h2>
      <p class="hinweis">{{ t('einsicht.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      <sw-karte>
        <form (ngSubmit)="speichern()" data-test="einsicht-form">
          <fieldset>
            <legend>{{ t('einsicht.art') }}</legend>
            @for (a of arten; track a) {
              <label>
                <input
                  type="radio"
                  name="art"
                  [value]="a"
                  [ngModel]="werte().art"
                  (ngModelChange)="werte.update((w) => ({ ...w, art: $event }))"
                  [attr.data-test]="'einsicht-' + a"
                />
                {{ t('einsicht.art_' + a) }}
              </label>
            }
          </fieldset>
          <fieldset [disabled]="werte().art === 'aus'">
            <legend>{{ t('einsicht.knoepfe') }}</legend>
            @for (k of knoepfe; track k) {
              <label>
                <input
                  type="checkbox"
                  [checked]="werte().knoepfe.includes(k)"
                  (change)="umschalten(k, $any($event.target).checked)"
                  [attr.data-test]="'knopf-' + k"
                />
                {{ t('einsicht.knopf_' + k) }}
              </label>
            }
            <p class="hinweis">{{ t('einsicht.hinweis_review') }}</p>
          </fieldset>
          <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
            {{ t('allgemein.speichern') }}
          </button>
        </form>
      </sw-karte>
    </section>
  `,
  styles: `
    fieldset {
      display: flex;
      flex-direction: column;
      gap: 0.4rem;
      margin-bottom: 1rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EinsichtVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly arten = EINSICHT_ARTEN;
  protected readonly knoepfe = EINSICHT_KNOEPFE;
  protected readonly werte = signal<EinsichtDto>({ art: 'anonym', knoepfe: [...EINSICHT_KNOEPFE] });

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(einsichtAbfragen, { mandant }),
  });

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.werte.set({ art: d.art, knoepfe: [...d.knoepfe] });
      }
    });
  }

  protected umschalten(knopf: string, an: boolean): void {
    this.werte.update((w) => ({ ...w, knoepfe: knopfUmschalten(w.knoepfe, knopf, an) }));
  }

  protected async speichern(): Promise<void> {
    await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(einsichtSpeichern, { mandant: this.kontext.kennung(), body: this.werte() }),
    );
  }
}
