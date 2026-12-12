import { ChangeDetectionStrategy, Component, computed, inject, resource } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meineChecklistenAbfragen } from '../../core/api/generiert/fn/checklisten/meine-checklisten-abfragen';
import { meineAusbildungAbfragen } from '../../core/api/generiert/fn/verwaltung/meine-ausbildung-abfragen';
import { MeineAusbildungDto } from '../../core/api/generiert/models/meine-ausbildung-dto';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Ein Hinweis zu einer Ausbildung. */
export interface Ausbildungshinweis {
  name: string;
  stand: 'abgelaufen' | 'laeuft_bald_ab' | 'fehlt';
}

/**
 * Ausbildungen mit Handlungsbedarf (AU-04): abgelaufen, läuft bald ab oder fehlende Pflicht-Ausbildung.
 * Fehlende freiwillige Ausbildungen sind kein Hinweis.
 */
export function ausbildungshinweise(a: MeineAusbildungDto | undefined): Ausbildungshinweis[] {
  if (!a) {
    return [];
  }
  const namen = new Map(a.faehigkeiten.map((f) => [f.id, f.name]));
  return a.person.staende
    .filter(
      (s) =>
        s.stand === 'abgelaufen' ||
        s.stand === 'laeuft_bald_ab' ||
        (s.stand === 'fehlt' && s.pflicht),
    )
    .filter((s) => namen.has(s.faehigkeitId))
    .map((s) => ({
      name: namen.get(s.faehigkeitId) ?? '',
      stand: s.stand as Ausbildungshinweis['stand'],
    }));
}

/**
 * Hinweise im Einsatzmenü ohne laufenden Einsatz: Ausbildungen mit Handlungsbedarf (AU-04) und offene Listen
 * «nach Einsatzende» bzw. fällige Fahrzeugkontrollen (CL-06). Ohne Hinweise bleibt der Bereich leer.
 */
@Component({
  selector: 'sw-hinweise',
  imports: [TranslocoDirective, RouterLink],
  template: `
    @if (ausbildung().length || offeneListen()) {
      <ul class="hinweise" *transloco="let t" data-test="hinweise">
        @for (h of ausbildung(); track h.name) {
          <li [class]="h.stand" data-test="hinweis-ausbildung">
            <a routerLink=".."
              >{{ t('hinweise.ausbildung_' + h.stand) }}:
              <span translate="no">{{ h.name }}</span></a
            >
          </li>
        }
        @if (offeneListen(); as n) {
          <li class="laeuft_bald_ab" data-test="hinweis-checklisten">
            <a routerLink="..">{{ t('hinweise.checklisten', { anzahl: n }) }}</a>
          </li>
        }
      </ul>
    }
  `,
  styles: `
    .hinweise {
      list-style: none;
      padding: 0;
      margin: 0 0 1rem;
      display: grid;
      gap: 0.35rem;
    }
    .hinweise li {
      padding: 0.5rem 0.7rem;
      border-radius: 6px;
      border-left: 4px solid var(--warnung, #d89614);
      background: var(--flaeche-2, rgba(0, 0, 0, 0.04));
    }
    .hinweise li.abgelaufen,
    .hinweise li.fehlt {
      border-left-color: var(--fehler, #c0392b);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Hinweise {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);

  private readonly ausbildungDaten = resource({
    params: () => this.kontext.kennung(),
    loader: ({ params: mandant }) => this.api.invoke(meineAusbildungAbfragen, { mandant }),
  });
  private readonly listen = resource({
    params: () => this.kontext.kennung(),
    loader: ({ params: mandant }) => this.api.invoke(meineChecklistenAbfragen, { mandant }),
  });

  protected readonly ausbildung = computed(() =>
    ausbildungshinweise(this.ausbildungDaten.hasValue() ? this.ausbildungDaten.value() : undefined),
  );
  protected readonly offeneListen = computed(() => {
    if (!this.listen.hasValue()) {
      return 0;
    }
    const d = this.listen.value();
    return (d?.listen.length ?? 0) + (d?.kontrollen.length ?? 0);
  });
}
