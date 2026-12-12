import { ChangeDetectionStrategy, Component, computed, inject, resource } from '@angular/core';
import { DatePipe } from '@angular/common';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meineChecklistenAbfragen } from '../../core/api/generiert/fn/checklisten/meine-checklisten-abfragen';
import { OffeneChecklisteDto } from '../../core/api/generiert/models/offene-checkliste-dto';
import { Karte } from '../../shared/karte/karte';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { ChecklistenAusfuellen } from './checklisten-ausfuellen';

/** Listen nach Einsätzen gruppiert. */
export function nachEinsatz(listen: OffeneChecklisteDto[]): {
  einsatzId: string;
  typname: string;
  meldung: string;
  beendet: string;
  listen: OffeneChecklisteDto['liste'][];
}[] {
  const gruppen = new Map<string, ReturnType<typeof nachEinsatz>[number]>();
  for (const l of listen) {
    let g = gruppen.get(l.einsatzId);
    if (!g) {
      g = {
        einsatzId: l.einsatzId,
        typname: l.typname,
        meldung: l.meldung,
        beendet: l.beendet,
        listen: [],
      };
      gruppen.set(l.einsatzId, g);
    }
    g.listen.push(l.liste);
  }
  return [...gruppen.values()];
}

/**
 * «Meine Checklisten» in der Übersicht: Listen für das Einsatzende (z. B. Material retablieren), die nach einem
 * beendeten Einsatz noch offen sind (CL-04), und fällige periodische Fahrzeugkontrollen (CL-07). Ohne offene Listen
 * bleibt die Karte weg.
 */
@Component({
  selector: 'sw-meine-checklisten',
  imports: [TranslocoDirective, DatePipe, Karte, ChecklistenAusfuellen],
  template: `
    @if (gruppen().length || kontrollen().length) {
      <sw-karte *transloco="let t" [titel]="t('checklisten.meine')" data-test="meine-checklisten">
        @if (kontrollen().length) {
          <h3>{{ t('checklisten.fahrzeugkontrollen') }}</h3>
          @for (k of kontrollen(); track k.liste.checklisteId + k.liste.fahrzeugId) {
            <p class="hinweis" data-test="kontrolle">
              @if (k.faellig) {
                {{ t('checklisten.faellig_seit', { zeit: (k.faellig | date: 'shortDate') }) }}
              } @else {
                {{ t('checklisten.noch_nie') }}
              }
            </p>
            <sw-checklisten-ausfuellen
              einsatzId=""
              [listen]="[k.liste]"
              (geaendert)="daten.reload()"
            />
          }
        }
        @for (g of gruppen(); track g.einsatzId) {
          <h3>
            <span translate="no">{{ g.typname }}</span>
            <small
              >· {{ t('checklisten.beendet_am', { zeit: (g.beendet | date: 'short') }) }}</small
            >
          </h3>
          <p class="hinweis" translate="no">{{ g.meldung }}</p>
          <sw-checklisten-ausfuellen
            [einsatzId]="g.einsatzId"
            [listen]="g.listen"
            (geaendert)="daten.reload()"
          />
        }
      </sw-karte>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MeineChecklisten {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineChecklistenAbfragen, { mandant }),
  });

  protected readonly gruppen = computed(() => nachEinsatz(this.daten.value()?.listen ?? []));
  protected readonly kontrollen = computed(() => this.daten.value()?.kontrollen ?? []);
}
