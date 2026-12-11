import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, resource } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { versionenAbfragen } from '../../core/api/generiert/fn/organisation/versionen-abfragen';
import { fehlerSchluessel } from '../../core/fehler';
import { VersionService, versionVergleichen } from '../../core/plattform/version.service';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from './organisation-kontext';

/** Übersicht «Versionen» (VS-07): Server-Version, Anzahl Geräte je App-Version und alle angemeldeten Geräte. */
@Component({
  selector: 'sw-versionen',
  imports: [TranslocoDirective, DatePipe, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('versionen.titel') }}</h2>
      <p>{{ t('versionen.server', { version: version.version() ?? '–' }) }}</p>
      @if (liste.error()) {
        <sw-meldung>{{ t(fehler(liste.error())) }}</sw-meldung>
      }
      @if (zusammenfassung().length) {
        <ul class="chips" data-test="versionen-zusammenfassung">
          @for (z of zusammenfassung(); track z.version) {
            <li class="chip" translate="no">{{ z.version }}: {{ z.anzahl }}</li>
          }
        </ul>
      }
      <div class="tabelle">
        <table class="liste" data-test="versionen">
          <thead>
            <tr>
              <th>{{ t('versionen.person') }}</th>
              <th>{{ t('versionen.art') }}</th>
              <th>{{ t('versionen.geraet') }}</th>
              <th>{{ t('versionen.version') }}</th>
              <th>{{ t('versionen.zuletzt') }}</th>
            </tr>
          </thead>
          <tbody>
            @for (g of liste.value() ?? []; track $index) {
              <tr>
                <td translate="no">{{ g.name }}</td>
                <td>{{ t(g.art === 'App' ? 'versionen.app' : 'versionen.browser') }}</td>
                <td translate="no">{{ g.geraet ?? '' }}</td>
                <td translate="no">{{ g.appVersion ?? '–' }}</td>
                <td class="hinweis">{{ g.zuletztVerwendetAm | date: 'dd.MM.yy HH:mm' }}</td>
              </tr>
            } @empty {
              <tr>
                <td class="hinweis">{{ t('versionen.leer') }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Versionen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly version = inject(VersionService);
  protected readonly fehler = fehlerSchluessel;

  protected readonly liste = resource({
    params: () => this.kontext.kennung(),
    loader: ({ params: mandant }) => this.api.invoke(versionenAbfragen, { mandant }),
  });

  /** Anzahl Geräte der App je gemeldeter Version, neueste zuerst. */
  protected readonly zusammenfassung = computed(() => {
    const zaehler = new Map<string, number>();
    for (const g of this.liste.value() ?? []) {
      if (g.art === 'App' && g.appVersion) {
        zaehler.set(g.appVersion, (zaehler.get(g.appVersion) ?? 0) + 1);
      }
    }
    return [...zaehler]
      .map(([version, anzahl]) => ({ version, anzahl }))
      .sort((a, b) => versionVergleichen(b.version, a.version));
  });
}
