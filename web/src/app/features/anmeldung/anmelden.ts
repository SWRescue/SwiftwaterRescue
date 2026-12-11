import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { fehlerSchluessel } from '../../core/fehler';
import { Meldung } from '../../shared/meldung/meldung';
import { Versionszeile } from '../../shared/version/versionszeile';

/** Anmeldung mit Anmeldename oder E-Mail (KO-01), bei Bedarf mit zweitem Faktor (KO-12). */
@Component({
  selector: 'sw-anmelden',
  imports: [TranslocoDirective, FormsModule, RouterLink, Meldung, Versionszeile],
  template: `
    <main *transloco="let t" class="seite schmal">
      <h1>{{ t('anmeldung.titel') }}</h1>
      @if (vorgang() === null) {
        <form (ngSubmit)="anmelden()" data-test="anmelden">
          <label class="feld">
            {{ t('anmeldung.anmeldename') }}
            <input
              name="anmeldename"
              [(ngModel)]="anmeldename"
              autocomplete="username"
              autocapitalize="none"
              required
            />
          </label>
          <label class="feld">
            {{ t('anmeldung.passwort') }}
            <input
              name="passwort"
              type="password"
              [(ngModel)]="passwort"
              autocomplete="current-password"
              required
            />
          </label>
          <div class="knoepfe">
            <button class="haupt" type="submit" [disabled]="laeuft()">
              {{ t('anmeldung.anmelden') }}
            </button>
            <a routerLink="/passwort-vergessen">{{ t('anmeldung.passwort_vergessen') }}</a>
          </div>
          <p class="hinweis">
            <a routerLink="/demo" data-test="link-demo">{{ t('demo.ausprobieren') }}</a>
            · <a routerLink="/hilfe" data-test="link-hilfe">{{ t('hilfe.titel') }}</a>
          </p>
          <p class="hinweis">
            <a routerLink="/rechtliches" data-test="link-rechtliches">{{
              t('rechtliches.titel')
            }}</a>
          </p>
        </form>
      } @else {
        <form (ngSubmit)="zweiFaktor()" data-test="zwei-faktor">
          <p>{{ t('anmeldung.zwei_faktor_erklaerung') }}</p>
          <label class="feld">
            {{ t('anmeldung.code') }}
            <input
              name="code"
              [(ngModel)]="code"
              autocomplete="one-time-code"
              inputmode="numeric"
              required
            />
          </label>
          <div class="knoepfe">
            <button class="haupt" type="submit" [disabled]="laeuft()">
              {{ t('anmeldung.bestaetigen') }}
            </button>
            <button type="button" (click)="zurueck()">{{ t('allgemein.zurueck') }}</button>
          </div>
        </form>
      }
      @if (fehler(); as fehler) {
        <sw-meldung data-test="fehler">{{ t(fehler) }}</sw-meldung>
      }
      <p><sw-versionszeile /></p>
    </main>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Anmelden {
  private readonly sitzung = inject(SitzungService);
  private readonly router = inject(Router);

  /** Seite, die nach der Anmeldung erscheint (Abfrageparameter `ziel`). */
  readonly ziel = input<string>();

  protected readonly anmeldename = signal('');
  protected readonly passwort = signal('');
  protected readonly code = signal('');
  protected readonly vorgang = signal<string | null>(null);
  protected readonly fehler = signal<string | null>(null);
  protected readonly laeuft = signal(false);

  protected anmelden(): Promise<void> {
    return this.ausfuehren(async () => {
      const ergebnis = await this.sitzung.anmelden(this.anmeldename().trim(), this.passwort());
      this.passwort.set('');
      if (ergebnis.art === 'zweiFaktor') {
        this.vorgang.set(ergebnis.vorgang);
        return;
      }
      await this.weiter();
    });
  }

  protected zweiFaktor(): Promise<void> {
    return this.ausfuehren(async () => {
      try {
        await this.sitzung.zweiFaktor(this.vorgang() ?? '', this.code().replace(/\s/g, ''));
      } finally {
        this.code.set('');
      }
      await this.weiter();
    });
  }

  protected zurueck(): void {
    this.vorgang.set(null);
    this.fehler.set(null);
  }

  private async ausfuehren(aufgabe: () => Promise<void>): Promise<void> {
    this.laeuft.set(true);
    this.fehler.set(null);
    try {
      await aufgabe();
    } catch (fehler) {
      const schluessel = fehlerSchluessel(fehler);
      if (schluessel === 'fehler.zwei_faktor.vorgang_abgelaufen') {
        this.vorgang.set(null);
      }
      this.fehler.set(schluessel);
    } finally {
      this.laeuft.set(false);
    }
  }

  private async weiter(): Promise<void> {
    const ziel = this.ziel();
    // Nur Pfade dieser Anwendung, nie eine fremde Adresse («//…», «https:…»).
    const sicher = ziel && /^\/(?![/\\])/.test(ziel) ? ziel : '/';
    await this.router.navigateByUrl(sicher);
  }
}
