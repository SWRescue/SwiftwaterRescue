import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { PasswortregelnDto } from '../core/api/generiert/models/passwortregeln-dto';

/** Regeln für ein neues Passwort als Liste (KO-08). */
@Component({
  selector: 'sw-passwortregeln',
  imports: [TranslocoDirective],
  template: `
    <ul *transloco="let t" class="hinweis" data-test="passwortregeln">
      <li>{{ t('passwort.regel_laenge', { anzahl: regeln().minLaenge }) }}</li>
      @if (+regeln().zeichenarten > 0) {
        <li>{{ t('passwort.regel_zeichenarten', { anzahl: regeln().zeichenarten }) }}</li>
      }
      @if (regeln().nichtBenutzername) {
        <li>{{ t('passwort.regel_benutzername') }}</li>
      }
      @if (regeln().keinHaeufiges) {
        <li>{{ t('passwort.regel_haeufig') }}</li>
      }
      @if (regeln().hatVerboteneBegriffe) {
        <li>{{ t('passwort.regel_begriffe') }}</li>
      }
    </ul>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Passwortregeln {
  readonly regeln = input.required<PasswortregelnDto>();
}
