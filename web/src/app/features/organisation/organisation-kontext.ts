import { Injectable, computed, inject, resource, signal } from '@angular/core';
import { Api } from '../../core/api/generiert/api';
import { rechteAbfragen } from '../../core/api/generiert/fn/konto/rechte-abfragen';
import { meineRechteAbfragen } from '../../core/api/generiert/fn/organisation/meine-rechte-abfragen';
import { RechtDto } from '../../core/api/generiert/models/recht-dto';
import { Rechtebereich } from '../../core/api/generiert/models/rechtebereich';

export const RECHTEBEREICHE: readonly Rechtebereich[] = [
  'EinsatzApp',
  'Uebungen',
  'Verwaltung',
  'Auswertung',
  'System',
  'Datenschutz',
];

/** Die gewählte Organisation und die eigenen Rechte darin; gilt für alle Seiten unter /o/:mandant. */
@Injectable()
export class OrganisationKontext {
  private readonly api = inject(Api);

  readonly kennung = signal('');
  readonly meineRechte = resource({
    params: () => this.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineRechteAbfragen, { mandant }),
  });
  /** Katalog aller Rechte, nach Bereich gruppiert (für die Rollen). */
  readonly katalog = resource({
    loader: async () => gruppieren(await this.api.invoke(rechteAbfragen)),
  });

  readonly darf = (recht: string) =>
    computed(() => this.meineRechte.value()?.rechte.includes(recht) ?? false);
}

function gruppieren(rechte: RechtDto[]): { bereich: Rechtebereich; rechte: string[] }[] {
  return RECHTEBEREICHE.map((bereich) => ({
    bereich,
    rechte: rechte.filter((r) => r.bereich === bereich).map((r) => r.schluessel),
  })).filter((g) => g.rechte.length > 0);
}
