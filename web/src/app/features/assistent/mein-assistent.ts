import { ChangeDetectionStrategy, Component, computed, inject, resource } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { assistentModiAbfragen } from '../../core/api/generiert/fn/assistent/assistent-modi-abfragen';
import { assistentWahlSpeichern } from '../../core/api/generiert/fn/assistent/assistent-wahl-speichern';
import type { Assistentmodus } from '../../core/api/generiert/models';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { FUNKTIONEN, MODI } from './assistent';

/** Modi bis zum freigegebenen Höchstmodus; freie Fragen nie «Begleitend». */
export function waehlbar(funktion: string, hoechst: Assistentmodus): Assistentmodus[] {
  const grenze = MODI.indexOf(hoechst);
  return MODI.filter((m, i) => i <= grenze && !(funktion === 'chat' && m === 'Begleitend'));
}

/** Eigene Wahl je Funktion (AI-04): weniger als freigegeben, nie mehr. Nur sichtbar mit Freigabe. */
@Component({
  selector: 'sw-mein-assistent',
  imports: [TranslocoDirective, Karte, Meldung],
  template: `
    @if (zeilen().length) {
      <sw-karte *transloco="let t">
        <h3>✨ {{ t('assistent.mein') }}</h3>
        <p class="hinweis">{{ t('assistent.mein_hinweis') }}</p>
        @if (aktion.meldung(); as m) {
          <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
        }
        @for (z of zeilen(); track z.funktion) {
          <label class="feld">
            {{ t('assistent.funktion.' + z.funktion) }}
            <select
              [value]="z.wahl"
              (change)="waehlen(z.funktion, $event)"
              [attr.data-test]="'wahl-' + z.funktion"
            >
              @for (m of z.modi; track m) {
                <option [value]="m" [selected]="m === z.wahl">
                  {{ t('assistent.modus.' + m) }}
                </option>
              }
            </select>
          </label>
        }
      </sw-karte>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeinAssistent {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();

  private readonly modi = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(assistentModiAbfragen, { mandant }),
  });

  protected readonly zeilen = computed(() => {
    const m = this.modi.value();
    if (!m?.bereit) {
      return [];
    }
    return FUNKTIONEN.filter((f) => (m.hoechst[f] ?? 'Aus') !== 'Aus').map((f) => {
      const modi = waehlbar(f, m.hoechst[f]);
      const wahl = m.wahl[f] && modi.includes(m.wahl[f]) ? m.wahl[f] : modi[modi.length - 1];
      return { funktion: f, modi, wahl };
    });
  });

  protected async waehlen(funktion: string, ereignis: Event): Promise<void> {
    const wert = (ereignis.target as HTMLSelectElement).value as Assistentmodus;
    const wahl: Record<string, Assistentmodus> = {};
    for (const z of this.zeilen()) {
      wahl[z.funktion] = z.funktion === funktion ? wert : z.wahl;
    }
    const ok = await this.aktion.ausfuehren('assistent.wahl_gespeichert', () =>
      this.api.invoke(assistentWahlSpeichern, { mandant: this.kontext.kennung(), body: { wahl } }),
    );
    if (ok) {
      this.modi.reload();
    }
  }
}
