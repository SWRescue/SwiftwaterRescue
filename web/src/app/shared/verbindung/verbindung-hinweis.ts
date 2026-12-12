import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Pwa } from '../../core/pwa/pwa';

/** Hinweis ohne Verbindung (PW-04): Die App zeigt den letzten Stand mit der Zeit der letzten Verbindung. */
@Component({
  selector: 'sw-verbindung-hinweis',
  imports: [TranslocoDirective, DatePipe],
  template: `
    <ng-container *transloco="let t">
      @if (sichtbar()) {
        <div class="offline" role="status" data-test="offline">
          @if (pwa.offlineSeit(); as seit) {
            {{ t('pwa.offline_stand', { zeit: (seit | date: 'dd.MM. HH:mm') }) }}
          } @else {
            {{ t('pwa.offline') }}
          }
        </div>
      }
    </ng-container>
  `,
  styles: `
    .offline {
      position: fixed;
      inset: 0 0 auto 0;
      z-index: 2000;
      padding: 0.25rem 0.75rem;
      text-align: center;
      font-size: 0.875rem;
      background: #8a5a00;
      color: #fff;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VerbindungHinweis {
  protected readonly pwa = inject(Pwa);
  protected readonly sichtbar = computed(
    () => !this.pwa.online() || this.pwa.offlineSeit() !== null,
  );
}
