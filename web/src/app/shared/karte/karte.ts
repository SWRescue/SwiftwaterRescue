import { ChangeDetectionStrategy, Component, input } from '@angular/core';

/** Abschnitt einer Seite als Karte mit optionalem Titel, wie die Abschnitte der Verwaltung der PHP-Version. */
@Component({
  selector: 'sw-karte',
  template: `
    @if (titel(); as titel) {
      <h2>{{ titel }}</h2>
    }
    <ng-content />
  `,
  styles: `
    :host {
      display: block;
      margin-block: 1rem;
      padding: 1rem;
      background: var(--panel);
      border: 1px solid var(--line);
      border-radius: 8px;
    }
  `,
  host: { role: 'region', '[attr.aria-label]': 'titel() || null' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Karte {
  /** Überschrift der Karte; ohne Titel bringt der Inhalt seine eigene mit. */
  readonly titel = input<string>();
}
