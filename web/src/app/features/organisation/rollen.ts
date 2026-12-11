import { ChangeDetectionStrategy, Component, inject, resource, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { rolleAendern } from '../../core/api/generiert/fn/organisation/rolle-aendern';
import { rolleAnlegen } from '../../core/api/generiert/fn/organisation/rolle-anlegen';
import { rolleEntfernen } from '../../core/api/generiert/fn/organisation/rolle-entfernen';
import { rollenAbfragen } from '../../core/api/generiert/fn/organisation/rollen-abfragen';
import { RolleDto } from '../../core/api/generiert/models/rolle-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { OrganisationKontext } from './organisation-kontext';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';

interface Entwurf {
  /** null = neue Rolle */
  id: string | null;
  name: string;
  vorausgewaehlt: boolean;
  /** Aufgebot (EI-15): alle Gruppen oder nur die gewählten. */
  alleGruppenAufbieten: boolean;
  aufbietbareGruppen: string[];
  rechte: string[];
}

/** Benutzerrollen mit ihren Rechten (BE-02 bis BE-05). */
@Component({
  selector: 'sw-rollen',
  imports: [TranslocoDirective, FormsModule, Karte, Meldung],
  templateUrl: './rollen.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Rollen {
  private readonly api = inject(Api);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly verwalten = this.kontext.darf('uroles');

  protected readonly rollen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(rollenAbfragen, { mandant }),
  });

  protected readonly entwurf = signal<Entwurf | null>(null);
  protected readonly nachfrage = signal(false);
  protected readonly meldung = signal<{ text: string; fehler: boolean } | null>(null);
  protected readonly laeuft = signal(false);

  protected bearbeiten(rolle: RolleDto | null): void {
    this.meldung.set(null);
    this.nachfrage.set(false);
    this.entwurf.set(
      rolle
        ? {
            id: rolle.id,
            name: rolle.name,
            vorausgewaehlt: rolle.vorausgewaehlt,
            alleGruppenAufbieten: rolle.alleGruppenAufbieten,
            aufbietbareGruppen: [...rolle.aufbietbareGruppen],
            rechte: [...rolle.rechte],
          }
        : {
            id: null,
            name: '',
            vorausgewaehlt: false,
            rechte: [],
            alleGruppenAufbieten: false,
            aufbietbareGruppen: [],
          },
    );
  }

  protected abbrechen(): void {
    this.entwurf.set(null);
    this.nachfrage.set(false);
  }

  protected gruppeUmschalten(id: string, an: boolean): void {
    this.entwurf.update((e) =>
      e
        ? {
            ...e,
            aufbietbareGruppen: an
              ? [...e.aufbietbareGruppen, id]
              : e.aufbietbareGruppen.filter((g) => g !== id),
          }
        : e,
    );
  }

  protected setzen<K extends 'name' | 'vorausgewaehlt' | 'alleGruppenAufbieten'>(
    feld: K,
    wert: Entwurf[K],
  ): void {
    this.entwurf.update((e) => (e ? { ...e, [feld]: wert } : e));
  }

  protected umschalten(recht: string, an: boolean): void {
    this.entwurf.update((e) =>
      e ? { ...e, rechte: an ? [...e.rechte, recht] : e.rechte.filter((r) => r !== recht) } : e,
    );
  }

  protected speichern(): Promise<void> {
    const entwurf = this.entwurf();
    if (!entwurf) {
      return Promise.resolve();
    }
    const mandant = this.kontext.kennung();
    const body = {
      name: entwurf.name.trim(),
      vorausgewaehlt: entwurf.vorausgewaehlt,
      rechte: entwurf.rechte,
      alleGruppenAufbieten: entwurf.alleGruppenAufbieten,
      aufbietbareGruppen: entwurf.alleGruppenAufbieten ? [] : entwurf.aufbietbareGruppen,
    };
    return this.ausfuehren(() =>
      entwurf.id
        ? this.api.invoke(rolleAendern, { mandant, id: entwurf.id, body })
        : this.api.invoke(rolleAnlegen, { mandant, body }),
    );
  }

  protected entfernen(): Promise<void> {
    const id = this.entwurf()?.id;
    if (!id) {
      return Promise.resolve();
    }
    if (!this.nachfrage()) {
      this.nachfrage.set(true);
      return Promise.resolve();
    }
    return this.ausfuehren(() =>
      this.api.invoke(rolleEntfernen, { mandant: this.kontext.kennung(), id }),
    );
  }

  private async ausfuehren(aufgabe: () => Promise<unknown>): Promise<void> {
    this.laeuft.set(true);
    this.meldung.set(null);
    try {
      await aufgabe();
      this.entwurf.set(null);
      this.meldung.set({ text: 'organisation.gespeichert', fehler: false });
      this.rollen.reload();
      this.kontext.meineRechte.reload();
    } catch (fehler) {
      this.meldung.set({ text: fehlerSchluessel(fehler), fehler: true });
    } finally {
      this.nachfrage.set(false);
      this.laeuft.set(false);
    }
  }
}
