import { Injectable, computed, inject, resource, signal } from '@angular/core';
import { Api } from '../../core/api/generiert/api';
import { rechteAbfragen } from '../../core/api/generiert/fn/konto/rechte-abfragen';
import { meineRechteAbfragen } from '../../core/api/generiert/fn/organisation/meine-rechte-abfragen';
import { personenAbfragen } from '../../core/api/generiert/fn/organisation/personen-abfragen';
import { gruppenAbfragen } from '../../core/api/generiert/fn/verwaltung/gruppen-abfragen';
import { einstellungenAbfragen } from '../../core/api/generiert/fn/verwaltung/einstellungen-abfragen';
import { GruppeDto } from '../../core/api/generiert/models/gruppe-dto';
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
  /** Erst laden, wenn die Mitgliedschaft feststeht (sonst 403 für Personen ohne Zugriff). */
  private readonly mitgliedParams = () =>
    this.meineRechte.hasValue() ? this.kennung() || undefined : undefined;
  readonly meineRechte = resource({
    params: () => this.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineRechteAbfragen, { mandant }),
  });
  /** Katalog aller Rechte, nach Bereich gruppiert (für die Rollen). */
  readonly katalog = resource({
    loader: async () => gruppieren(await this.api.invoke(rechteAbfragen)),
  });

  /** Einsatzgruppen der Organisation (für Farbpunkte, Filter und Auswahl). */
  readonly gruppen = resource({
    params: () => this.mitgliedParams(),
    loader: ({ params: mandant }) => this.api.invoke(gruppenAbfragen, { mandant }),
  });
  /** Namen und Status aller Personen, für Auswahllisten. */
  readonly personen = resource({
    params: () => this.mitgliedParams(),
    loader: ({ params: mandant }) => this.api.invoke(personenAbfragen, { mandant }),
  });
  readonly einstellungen = resource({
    params: () => this.mitgliedParams(),
    loader: ({ params: mandant }) => this.api.invoke(einstellungenAbfragen, { mandant }),
  });

  /** Name je Person. */
  readonly namen = computed(
    () => new Map((this.personen.value() ?? []).map((p) => [p.kontoId, p.name])),
  );

  /** Gruppen, deren Farbe beim Namen erscheint, je Person (EI-24). */
  readonly punkte = computed(() => {
    const karte = new Map<string, GruppeDto[]>();
    for (const gruppe of this.gruppen.value() ?? []) {
      if (!gruppe.aktiv || !gruppe.farbeBeimNamen) {
        continue;
      }
      for (const kontoId of gruppe.mitglieder) {
        karte.set(kontoId, [...(karte.get(kontoId) ?? []), gruppe]);
      }
    }
    return karte;
  });

  readonly darf = (recht: string) =>
    computed(() => this.meineRechte.value()?.rechte.includes(recht) ?? false);
}

/** Farbe nur als #rrggbb in style-Attribute (KO-11). */
export function farbe(wert: string | null | undefined): string {
  return wert && /^#[0-9a-f]{6}$/i.test(wert) ? wert : '#888888';
}

function gruppieren(rechte: RechtDto[]): { bereich: Rechtebereich; rechte: string[] }[] {
  return RECHTEBEREICHE.map((bereich) => ({
    bereich,
    rechte: rechte.filter((r) => r.bereich === bereich).map((r) => r.schluessel),
  })).filter((g) => g.rechte.length > 0);
}
