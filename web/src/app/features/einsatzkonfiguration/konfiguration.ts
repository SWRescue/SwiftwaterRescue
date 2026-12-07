import { Injectable, inject, resource } from '@angular/core';
import { Api } from '../../core/api/generiert/api';
import { einsatzkonfigurationAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/einsatzkonfiguration-abfragen';
import { OrganisationKontext } from '../organisation/organisation-kontext';

export const KATEGORIEN = ['Primaer', 'Sekundaer', 'FreiesEreignis'] as const;
export const ALARMSTUFEN = ['Kritisch', 'Hoch', 'Normal', 'Leise', 'Keine'] as const;
export const BEZUEGE = ['Kein', 'Optional', 'Pflicht'] as const;

/** Einsatzkonfiguration der gewählten Organisation; jede Seite lädt sie selbst (Recht «Einsatz einstellen» oder «Funktionen einstellen»). */
@Injectable()
export class Konfiguration {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);

  readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(einsatzkonfigurationAbfragen, { mandant }),
  });
}
