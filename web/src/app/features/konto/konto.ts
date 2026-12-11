import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { Api } from '../../core/api/generiert/api';
import { einladungBeantworten } from '../../core/api/generiert/fn/konto/einladung-beantworten';
import { passwortAendern } from '../../core/api/generiert/fn/konto/passwort-aendern';
import { passwortregelnAbfragen } from '../../core/api/generiert/fn/konto/passwortregeln-abfragen';
import { fehlerSchluessel } from '../../core/fehler';
import { Passwortregeln } from '../../shared/passwortregeln';
import { ZweiFaktor } from './zwei-faktor';
import { Profil } from './profil';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';

/** Eigenes Konto: Profil und Geräte, Organisationen und Einladungen, Passwort (KO-05), zweiter Faktor (KO-12). */
import { Versionszeile } from '../../shared/version/versionszeile';
@Component({
  selector: 'sw-konto',
  imports: [
    TranslocoDirective,
    FormsModule,
    RouterLink,
    Passwortregeln,
    ZweiFaktor,
    Profil,
    Karte,
    Meldung,
    Versionszeile,
  ],
  templateUrl: './konto.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Konto {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly sitzung = inject(SitzungService);

  protected readonly einladungen = computed(
    () => this.sitzung.ich()?.organisationen.filter((o) => o.eingeladen) ?? [],
  );
  protected readonly organisationen = computed(
    () => this.sitzung.ich()?.organisationen.filter((o) => !o.eingeladen) ?? [],
  );
  protected readonly regeln = resource({
    loader: () => this.api.invoke(passwortregelnAbfragen),
  });

  protected readonly aktuell = signal('');
  protected readonly neu = signal('');
  protected readonly wiederholung = signal('');
  /** Andere Browser und Apps abmelden (KO-08); die eigene Sitzung bleibt. */
  protected readonly andereAbmelden = signal(true);
  protected readonly meldung = signal<{ text: string; fehler: boolean } | null>(null);
  protected readonly laeuft = signal(false);

  protected async passwortAendern(): Promise<void> {
    if (this.neu() !== this.wiederholung()) {
      this.meldung.set({ text: 'passwort.nicht_gleich', fehler: true });
      return;
    }
    const warErzwungen = this.sitzung.ich()?.passwortWechselNoetig === true;
    await this.ausfuehren(async () => {
      await this.api.invoke(passwortAendern, {
        body: {
          aktuell: this.aktuell(),
          neu: this.neu(),
          andereAbmelden: this.andereAbmelden(),
        },
      });
      this.aktuell.set('');
      this.neu.set('');
      this.wiederholung.set('');
      await this.sitzung.ichLaden();
      this.meldung.set({ text: 'passwort.geaendert', fehler: false });
      if (warErzwungen) {
        await this.router.navigateByUrl('/');
      }
    });
  }

  protected beantworten(kennung: string, annehmen: boolean): Promise<void> {
    return this.ausfuehren(async () => {
      await this.api.invoke(einladungBeantworten, { kennung, annehmen });
      await this.sitzung.ichLaden();
    });
  }

  private async ausfuehren(aufgabe: () => Promise<void>): Promise<void> {
    this.laeuft.set(true);
    this.meldung.set(null);
    try {
      await aufgabe();
    } catch (fehler) {
      this.meldung.set({ text: fehlerSchluessel(fehler), fehler: true });
    } finally {
      this.laeuft.set(false);
    }
  }
}
