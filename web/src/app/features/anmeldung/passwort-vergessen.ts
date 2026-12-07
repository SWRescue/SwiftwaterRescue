import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { passwortVergessen } from '../../core/api/generiert/fn/konto/passwort-vergessen';
import { fehlerSchluessel } from '../../core/fehler';
import { Meldung } from '../../shared/meldung/meldung';

/** Link zum Zurücksetzen per E-Mail anfordern (KO-07). Verrät nie, ob es das Konto gibt. */
@Component({
  selector: 'sw-passwort-vergessen',
  imports: [TranslocoDirective, FormsModule, RouterLink, Meldung],
  template: `
    <main *transloco="let t" class="seite schmal">
      <h1>{{ t('passwort.vergessen_titel') }}</h1>
      @if (gesendet()) {
        <sw-meldung art="erfolg" data-test="gesendet">
          {{ t('passwort.vergessen_gesendet') }}
        </sw-meldung>
        <a routerLink="/anmelden">{{ t('anmeldung.zur_anmeldung') }}</a>
      } @else {
        <p>{{ t('passwort.vergessen_erklaerung') }}</p>
        <form (ngSubmit)="senden()">
          <label class="feld">
            {{ t('anmeldung.anmeldename') }}
            <input
              name="anmeldename"
              [(ngModel)]="eingabe"
              autocomplete="username"
              autocapitalize="none"
              required
            />
          </label>
          <div class="knoepfe">
            <button class="haupt" type="submit" [disabled]="laeuft()">
              {{ t('passwort.link_senden') }}
            </button>
            <a routerLink="/anmelden">{{ t('allgemein.abbrechen') }}</a>
          </div>
        </form>
        @if (fehler(); as fehler) {
          <sw-meldung>{{ t(fehler) }}</sw-meldung>
        }
      }
    </main>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PasswortVergessen {
  private readonly api = inject(Api);

  protected readonly eingabe = signal('');
  protected readonly gesendet = signal(false);
  protected readonly fehler = signal<string | null>(null);
  protected readonly laeuft = signal(false);

  protected async senden(): Promise<void> {
    this.laeuft.set(true);
    this.fehler.set(null);
    try {
      await this.api.invoke(passwortVergessen, {
        body: { anmeldenameOderEmail: this.eingabe().trim() },
      });
      this.gesendet.set(true);
    } catch (fehler) {
      this.fehler.set(fehlerSchluessel(fehler));
    } finally {
      this.laeuft.set(false);
    }
  }
}
