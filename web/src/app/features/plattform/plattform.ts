import { ChangeDetectionStrategy, Component, inject, resource, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { mandantAendern } from '../../core/api/generiert/fn/plattform-administration/mandant-aendern';
import { mandantAnlegen } from '../../core/api/generiert/fn/plattform-administration/mandant-anlegen';
import { mandantenAbfragen } from '../../core/api/generiert/fn/plattform-administration/mandanten-abfragen';
import { systemadministratorEinsetzen } from '../../core/api/generiert/fn/plattform-administration/systemadministrator-einsetzen';
import { MandantDto } from '../../core/api/generiert/models/mandant-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { GeodatenQuellen } from './geodaten-quellen';

/** Plattform-Administration: Organisationen anlegen, umbenennen, sperren, Systemadministration einsetzen. */
@Component({
  selector: 'sw-plattform',
  imports: [TranslocoDirective, FormsModule, DatePipe, Karte, Meldung, GeodatenQuellen],
  templateUrl: './plattform.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Plattform {
  private readonly api = inject(Api);

  protected readonly mandanten = resource({ loader: () => this.api.invoke(mandantenAbfragen) });

  protected readonly neu = { kennung: signal(''), name: signal('') };
  /** Organisation, deren Angaben offen sind. */
  protected readonly offen = signal<string | null>(null);
  protected readonly name = signal('');
  protected readonly admin = {
    anmeldename: signal(''),
    name: signal(''),
    email: signal(''),
    passwort: signal(''),
  };
  protected readonly meldung = signal<{ text: string; fehler: boolean } | null>(null);
  protected readonly laeuft = signal(false);

  protected oeffnen(mandant: MandantDto): void {
    this.offen.set(this.offen() === mandant.kennung ? null : mandant.kennung);
    this.name.set(mandant.name);
    Object.values(this.admin).forEach((feld) => feld.set(''));
    this.meldung.set(null);
  }

  protected anlegen(): Promise<void> {
    return this.ausfuehren('plattform.angelegt', async () => {
      await this.api.invoke(mandantAnlegen, {
        body: { kennung: this.neu.kennung().trim().toLowerCase(), name: this.neu.name().trim() },
      });
      this.neu.kennung.set('');
      this.neu.name.set('');
    });
  }

  protected aendern(mandant: MandantDto, aktiv: boolean): Promise<void> {
    return this.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(mandantAendern, {
        kennung: mandant.kennung,
        body: { name: this.offen() === mandant.kennung ? this.name().trim() : mandant.name, aktiv },
      }),
    );
  }

  protected adminEinsetzen(kennung: string): Promise<void> {
    const leer = (wert: string) => wert.trim() || null;
    return this.ausfuehren('plattform.admin_eingesetzt', async () => {
      const mitglied = await this.api.invoke(systemadministratorEinsetzen, {
        kennung,
        body: {
          anmeldename: this.admin.anmeldename().trim(),
          name: leer(this.admin.name()),
          email: leer(this.admin.email()),
          passwort: this.admin.passwort() || null,
        },
      });
      Object.values(this.admin).forEach((feld) => feld.set(''));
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
      this.mandanten.reload();
    } catch (fehler) {
      this.meldung.set({ text: fehlerSchluessel(fehler), fehler: true });
    } finally {
      this.laeuft.set(false);
    }
  }
}
