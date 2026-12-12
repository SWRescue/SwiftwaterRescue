import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { mitgliedAufnehmen } from '../../core/api/generiert/fn/organisation/mitglied-aufnehmen';
import { mitgliedDeaktivieren } from '../../core/api/generiert/fn/organisation/mitglied-deaktivieren';
import { mitgliedEntfernen } from '../../core/api/generiert/fn/organisation/mitglied-entfernen';
import { mitgliedReaktivieren } from '../../core/api/generiert/fn/organisation/mitglied-reaktivieren';
import { mitgliedTelefonSetzen } from '../../core/api/generiert/fn/organisation/mitglied-telefon-setzen';
import { mitgliederAbfragen } from '../../core/api/generiert/fn/organisation/mitglieder-abfragen';
import { passwortZuruecksetzen } from '../../core/api/generiert/fn/organisation/passwort-zuruecksetzen';
import { rollenAbfragen } from '../../core/api/generiert/fn/organisation/rollen-abfragen';
import { rollenZuweisen } from '../../core/api/generiert/fn/organisation/rollen-zuweisen';
import { zweiFaktorZuruecksetzen } from '../../core/api/generiert/fn/organisation/zwei-faktor-zuruecksetzen';
import { MitgliedDto } from '../../core/api/generiert/models/mitglied-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { OrganisationKontext, farbe } from './organisation-kontext';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { Name } from './name';

/**
 * Personen der Organisation: aufnehmen, Rollen zuweisen, Passwort und zweiten Faktor zurücksetzen (BE-01, KO-07),
 * deaktivieren und löschen (BE-06, BE-07); aktive und deaktivierte getrennt, mit Suche.
 */
@Component({
  selector: 'sw-mitglieder',
  imports: [TranslocoDirective, FormsModule, DatePipe, Karte, Meldung, Name],
  templateUrl: './mitglieder.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Mitglieder {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly mandant = this.kontext.kennung;

  protected readonly mitglieder = resource({
    params: () => this.mandant() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(mitgliederAbfragen, { mandant }),
  });
  protected readonly rollen = resource({
    params: () => this.mandant() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(rollenAbfragen, { mandant }),
  });
  protected readonly suche = signal('');
  protected readonly darfLoeschen = this.kontext.darf('purge');
  private readonly gefiltert = computed(() => {
    const suche = this.suche().trim().toLowerCase();
    return (this.mitglieder.value() ?? []).filter(
      (m) =>
        !suche ||
        [
          m.name,
          m.anmeldename,
          m.email ?? '',
          ...m.rollen.map((r) => this.rollenNamen().get(r) ?? ''),
          ...(this.gruppenJePerson().get(m.kontoId) ?? []).map((g) => g.name),
        ].some((w) => w.toLowerCase().includes(suche)),
    );
  });
  protected readonly aktive = computed(() => this.gefiltert().filter((m) => !m.deaktiviert));
  protected readonly deaktivierte = computed(() => this.gefiltert().filter((m) => m.deaktiviert));

  /** Einsatzgruppen je Person für die Karte und die Suche (BE-09, BE-10). */
  protected readonly gruppenJePerson = computed(() => {
    const karte = new Map<string, { name: string; farbe: string }[]>();
    for (const g of this.kontext.gruppen.value() ?? []) {
      if (!g.aktiv) continue;
      for (const id of g.mitglieder) {
        karte.set(id, [...(karte.get(id) ?? []), { name: g.name, farbe: g.farbe }]);
      }
    }
    return karte;
  });
  protected readonly farbe = farbe;

  protected readonly rollenNamen = computed(
    () => new Map((this.rollen.value() ?? []).map((r) => [r.id, r.name])),
  );

  /** Person, deren Angaben gerade offen sind. */
  protected readonly offen = signal<string | null>(null);
  protected readonly auswahl = signal<string[]>([]);
  protected readonly neuesPasswort = signal('');
  protected readonly telefon = signal('');
  protected readonly nachfrage = signal<string | null>(null);

  protected readonly aufnehmenOffen = signal(false);
  protected readonly neu = {
    anmeldename: signal(''),
    name: signal(''),
    email: signal(''),
    passwort: signal(''),
  };

  protected readonly meldung = signal<{ text: string; fehler: boolean } | null>(null);
  protected readonly laeuft = signal(false);

  protected oeffnen(mitglied: MitgliedDto): void {
    const schliessen = this.offen() === mitglied.kontoId;
    this.offen.set(schliessen ? null : mitglied.kontoId);
    this.auswahl.set([...mitglied.rollen]);
    this.neuesPasswort.set('');
    this.telefon.set(mitglied.telefon ?? '');
    this.nachfrage.set(null);
    this.meldung.set(null);
  }

  protected umschalten(rolleId: string, an: boolean): void {
    this.auswahl.update((liste) =>
      an ? [...liste, rolleId] : liste.filter((id) => id !== rolleId),
    );
  }

  protected rollenSpeichern(kontoId: string): Promise<void> {
    return this.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(rollenZuweisen, {
        mandant: this.mandant(),
        kontoId,
        body: { rollen: this.auswahl() },
      }),
    );
  }

  protected passwortSetzen(kontoId: string): Promise<void> {
    return this.ausfuehren('organisation.passwort_gesetzt', async () => {
      await this.api.invoke(passwortZuruecksetzen, {
        mandant: this.mandant(),
        kontoId,
        body: { passwort: this.neuesPasswort() },
      });
      this.neuesPasswort.set('');
    });
  }

  protected telefonSetzen(kontoId: string): Promise<void> {
    return this.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(mitgliedTelefonSetzen, {
        mandant: this.mandant(),
        kontoId,
        body: { telefon: this.telefon().trim() || null },
      }),
    );
  }

  protected zweiFaktorZuruecksetzen(kontoId: string): Promise<void> {
    if (this.nachfrage() !== kontoId) {
      this.nachfrage.set(kontoId);
      return Promise.resolve();
    }
    return this.ausfuehren('organisation.zwei_faktor_zurueckgesetzt', () =>
      this.api.invoke(zweiFaktorZuruecksetzen, { mandant: this.mandant(), kontoId }),
    );
  }

  protected aktivSetzen(kontoId: string, aktiv: boolean): Promise<void> {
    const mandant = this.mandant();
    return this.ausfuehren(
      aktiv ? 'organisation.reaktiviert' : 'organisation.deaktiviert_meldung',
      () =>
        aktiv
          ? this.api.invoke(mitgliedReaktivieren, { mandant, kontoId })
          : this.api.invoke(mitgliedDeaktivieren, { mandant, kontoId }),
    );
  }

  /** Löschen mit Rückfrage (zweiter Klick). */
  protected loeschen(kontoId: string): Promise<void> {
    if (this.nachfrage() !== 'l:' + kontoId) {
      this.nachfrage.set('l:' + kontoId);
      return Promise.resolve();
    }
    return this.ausfuehren('organisation.geloescht', async () => {
      await this.api.invoke(mitgliedEntfernen, { mandant: this.mandant(), kontoId });
      this.offen.set(null);
      this.kontext.personen.reload();
    });
  }

  /** Löschen anbieten: Einladungen, Konten ohne Anmeldung oder mit «Endgültig löschen» (BE-07, BE-13). */
  protected loeschbar(m: MitgliedDto): boolean {
    return m.eingeladen || !m.letzteAnmeldungAm || this.darfLoeschen();
  }

  protected aufnehmen(): Promise<void> {
    const leer = (wert: string) => wert.trim() || null;
    return this.ausfuehren('organisation.aufgenommen', async () => {
      const mitglied = await this.api.invoke(mitgliedAufnehmen, {
        mandant: this.mandant(),
        body: {
          anmeldename: this.neu.anmeldename().trim(),
          name: leer(this.neu.name()),
          email: leer(this.neu.email()),
          passwort: this.neu.passwort() || null,
          rollen: null,
        },
      });
      Object.values(this.neu).forEach((feld) => feld.set(''));
      this.aufnehmenOffen.set(false);
      if (mitglied.eingeladen) {
        this.meldung.set({ text: 'organisation.eingeladen_meldung', fehler: false });
      }
    });
  }

  private async ausfuehren(erfolg: string, aufgabe: () => Promise<unknown>): Promise<void> {
    this.laeuft.set(true);
    this.meldung.set(null);
    try {
      await aufgabe();
      if (!this.meldung()) {
        this.meldung.set({ text: erfolg, fehler: false });
      }
      this.nachfrage.set(null);
      this.mitglieder.reload();
    } catch (fehler) {
      this.meldung.set({ text: fehlerSchluessel(fehler), fehler: true });
    } finally {
      this.laeuft.set(false);
    }
  }
}
