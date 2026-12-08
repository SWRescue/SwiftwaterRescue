import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meinKaelteschutzAbfragen } from '../../core/api/generiert/fn/sicherheit/mein-kaelteschutz-abfragen';
import { meinKaelteschutzSetzen } from '../../core/api/generiert/fn/sicherheit/mein-kaelteschutz-setzen';
import { meineMessstationenSetzen } from '../../core/api/generiert/fn/sicherheit/meine-messstationen-setzen';
import { messstationenAbfragen } from '../../core/api/generiert/fn/sicherheit/messstationen-abfragen';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { stationText } from '../umwelt/pegel';

/**
 * Persönliche Vorgaben in einer Organisation: eigener Kälteschutz (WZT-01) und gemerkte Messstationen (PA-07).
 */
@Component({
  selector: 'sw-meine-sicherheit',
  imports: [TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <sw-karte *transloco="let t" [titel]="t('sicherheit.meine_titel')">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (kaelteschutz.value(); as k) {
        @if (k.angeboten.length) {
          <label class="feld">
            {{ t('sicherheit.kaelteschutz') }}
            <select
              name="kaelteschutz"
              data-test="mein-kaelteschutz"
              [ngModel]="k.kaelteschutz ?? ''"
              (ngModelChange)="kaelteschutzSetzen($event)"
            >
              <option value="">{{ t('sicherheit.keine_vorgabe') }}</option>
              @for (s of k.angeboten; track s) {
                <option [value]="s">{{ t('sicherheit.schutz.' + s) }}</option>
              }
            </select>
          </label>
        }
      }
      <label class="feld">
        {{ t('sicherheit.stationen_suchen') }}
        <input name="suche" [ngModel]="suche()" (ngModelChange)="suche.set($event)" />
      </label>
      <ul class="liste" data-test="meine-stationen">
        @for (s of sichtbar(); track s.id) {
          <li>
            <label class="zeile">
              <input
                type="checkbox"
                [checked]="meine().includes(s.id)"
                [disabled]="aktion.laeuft()"
                (change)="stationUmschalten(s.id)"
              />
              <span translate="no">{{ s.gewaesser }}, {{ s.name }}</span>
            </label>
            <small>{{ text(s) }}</small>
          </li>
        }
      </ul>
    </sw-karte>
  `,
  styles: `
    .liste {
      list-style: none;
      padding: 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeineSicherheit {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly aktion = new Aktion();
  protected readonly suche = signal('');

  private readonly mandant = () => this.kontext.kennung() || undefined;
  protected readonly kaelteschutz = resource({
    params: this.mandant,
    loader: ({ params: mandant }) => this.api.invoke(meinKaelteschutzAbfragen, { mandant }),
  });
  private readonly stationen = resource({
    params: this.mandant,
    loader: ({ params: mandant }) => this.api.invoke(messstationenAbfragen, { mandant }),
  });
  protected readonly meine = computed(() => this.stationen.value()?.meine ?? []);
  /** Gemerkte Stationen zuerst, dann Treffer der Suche (höchstens 20). */
  protected readonly sichtbar = computed(() => {
    const alle = this.stationen.value()?.stationen ?? [];
    const meine = this.meine();
    const q = this.suche().trim().toLowerCase();
    const treffer = q
      ? alle.filter(
          (s) =>
            !meine.includes(s.id) && `${s.gewaesser} ${s.name} ${s.id}`.toLowerCase().includes(q),
        )
      : [];
    return [...alle.filter((s) => meine.includes(s.id)), ...treffer.slice(0, 20)];
  });

  protected text(s: Parameters<typeof stationText>[0]): string {
    return stationText(s, (k, p) => this.transloco.translate(k, p));
  }

  protected async kaelteschutzSetzen(wert: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(meinKaelteschutzSetzen, {
          mandant: this.kontext.kennung(),
          body: { kaelteschutz: wert || null },
        }),
      )
    ) {
      this.kaelteschutz.reload();
    }
  }

  protected async stationUmschalten(id: string): Promise<void> {
    const meine = this.meine();
    const stationen = meine.includes(id) ? meine.filter((x) => x !== id) : [...meine, id];
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(meineMessstationenSetzen, {
          mandant: this.kontext.kennung(),
          body: { stationen },
        }),
      )
    ) {
      this.stationen.reload();
    }
  }
}
