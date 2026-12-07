import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Art einer Meldung; bestimmt Farbe und ob Hilfsmittel sie sofort vorlesen. */
export type MeldungArt = 'fehler' | 'erfolg' | 'hinweis';

/** Hervorgehobene Meldung (Fehler, Erfolg, Hinweis) als Kasten mit farbigem Rand. */
@Component({
  selector: 'sw-meldung',
  template: '<ng-content />',
  styles: `
    :host {
      display: block;
      margin-block: 0.8rem;
      padding: 0.6rem 0.8rem;
      border: 1px solid var(--line);
      border-left-width: 4px;
      border-radius: 6px;
      background: var(--card);
      overflow-wrap: anywhere;
    }
    :host(.fehler) {
      border-color: var(--alarm);
      background: color-mix(in srgb, var(--alarm) 12%, transparent);
      color: var(--errtx);
    }
    :host(.erfolg) {
      border-color: var(--ok);
      background: color-mix(in srgb, var(--ok) 12%, transparent);
      color: var(--oktx);
    }
    :host(.hinweis) {
      border-left-color: var(--ex);
    }
  `,
  host: { '[class]': 'art()', '[attr.role]': 'rolle()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Meldung {
  readonly art = input<MeldungArt>('fehler');

  protected readonly rolle = computed(() => (this.art() === 'fehler' ? 'alert' : 'status'));
}
