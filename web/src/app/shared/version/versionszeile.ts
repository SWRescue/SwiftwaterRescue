import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { VersionService } from '../../core/plattform/version.service';

/**
 * Version der Anwendung (VS-04); angemeldet im Test- und Entwicklungssystem mit Stand (VS-03).
 * Mit `neuigkeiten` auch der Link «Was ist neu» (VS-05).
 */
@Component({
  selector: 'sw-versionszeile',
  imports: [TranslocoDirective],
  template: `
    @if (version.info(); as info) {
      <span *transloco="let t" class="zeile" data-test="versionszeile">
        {{ t('version.version', { version: info.version }) }}
        @if (info.stand) {
          <span translate="no" data-test="stand">({{ info.stand }})</span>
        }
        @if (neuigkeiten()) {
          <button
            type="button"
            class="link"
            (click)="version.alleZeigen()"
            data-test="was-ist-neu-oeffnen"
          >
            {{ t('version.was_ist_neu') }}
          </button>
        }
      </span>
    }
  `,
  styles: `
    .zeile {
      display: inline-flex;
      flex-wrap: wrap;
      gap: 0.5rem;
      align-items: baseline;
      font-size: 0.85rem;
      opacity: 0.8;
    }
    .link {
      padding: 0;
      border: 0;
      background: none;
      color: inherit;
      text-decoration: underline;
      cursor: pointer;
      font-size: inherit;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Versionszeile {
  protected readonly version = inject(VersionService);
  readonly neuigkeiten = input(false);
}
