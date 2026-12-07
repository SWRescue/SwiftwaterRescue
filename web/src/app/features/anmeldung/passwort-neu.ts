import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { passwortNeu } from '../../core/api/generiert/fn/konto/passwort-neu';
import { fehlerSchluessel } from '../../core/fehler';

/** Neues Passwort über den Link aus der E-Mail setzen (KO-07). */
@Component({
  selector: 'sw-passwort-neu',
  imports: [TranslocoDirective, FormsModule, RouterLink],
  template: `
    <main *transloco="let t" class="seite schmal">
      <h1>{{ t('passwort.neu_titel') }}</h1>
      @if (gesetzt()) {
        <p class="erfolg" role="status" data-test="gesetzt">{{ t('passwort.neu_gesetzt') }}</p>
        <a routerLink="/anmelden">{{ t('anmeldung.zur_anmeldung') }}</a>
      } @else if (!token()) {
        <p class="fehler" role="alert">{{ t('fehler.passwort.link_ungueltig') }}</p>
      } @else {
        <form (ngSubmit)="setzen()">
          <label class="feld">
            {{ t('passwort.neu') }}
            <input
              name="neu"
              type="password"
              [(ngModel)]="neu"
              autocomplete="new-password"
              required
            />
          </label>
          <label class="feld">
            {{ t('passwort.wiederholen') }}
            <input
              name="wiederholung"
              type="password"
              [(ngModel)]="wiederholung"
              autocomplete="new-password"
              required
            />
          </label>
          <div class="knoepfe">
            <button class="haupt" type="submit" [disabled]="laeuft()">
              {{ t('passwort.setzen') }}
            </button>
          </div>
        </form>
        @if (fehler(); as fehler) {
          <p class="fehler" role="alert" data-test="fehler">{{ t(fehler) }}</p>
        }
      }
    </main>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PasswortNeu {
  private readonly api = inject(Api);

  /** Einmaltoken aus dem Link (Abfrageparameter `token`). */
  readonly token = input<string>();

  protected readonly neu = signal('');
  protected readonly wiederholung = signal('');
  protected readonly gesetzt = signal(false);
  protected readonly fehler = signal<string | null>(null);
  protected readonly laeuft = signal(false);

  protected async setzen(): Promise<void> {
    if (this.neu() !== this.wiederholung()) {
      this.fehler.set('passwort.nicht_gleich');
      return;
    }
    this.laeuft.set(true);
    this.fehler.set(null);
    try {
      await this.api.invoke(passwortNeu, { body: { token: this.token() ?? '', neu: this.neu() } });
      this.gesetzt.set(true);
    } catch (fehler) {
      this.fehler.set(fehlerSchluessel(fehler));
    } finally {
      this.laeuft.set(false);
    }
  }
}
