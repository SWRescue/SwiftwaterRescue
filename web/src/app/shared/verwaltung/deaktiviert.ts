import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';

/** Schlüssel im Gerät für die aufgeklappten Gruppen «Deaktiviert» (VW-10). */
export const DEAKTIVIERT_SCHLUESSEL = 'sw.verwaltung.deaktiviert';

function gelesen(): string[] {
  try {
    const w = JSON.parse(localStorage.getItem(DEAKTIVIERT_SCHLUESSEL) ?? '[]');
    return Array.isArray(w) ? w.filter((x): x is string => typeof x === 'string') : [];
  } catch {
    return [];
  }
}

/**
 * Deaktivierte Einträge getrennt in einer zugeklappten Gruppe «Deaktiviert (N)» (VW-10); ob die
 * Gruppe aufgeklappt ist, merkt sich das Gerät je Schlüssel. Ohne Einträge erscheint nichts.
 */
@Component({
  selector: 'sw-deaktiviert',
  imports: [TranslocoDirective],
  template: `
    @if (anzahl() > 0) {
      <details
        *transloco="let t"
        [open]="offen()"
        (toggle)="umschalten($any($event.target).open)"
        [attr.data-test]="'deaktiviert-' + schluessel()"
      >
        <summary>{{ t('allgemein.deaktiviert', { anzahl: anzahl() }) }}</summary>
        <ng-content />
      </details>
    }
  `,
  styles: `
    summary {
      cursor: pointer;
      color: var(--muted);
      margin-block: 0.5rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Deaktiviert {
  readonly anzahl = input.required<number>();
  /** Eindeutiger Name der Gruppe, z. B. `fahrzeuge`. */
  readonly schluessel = input.required<string>();
  private readonly gemerkt = signal(gelesen());
  protected readonly offen = computed(() => this.gemerkt().includes(this.schluessel()));

  protected umschalten(offen: boolean): void {
    if (offen === this.offen()) {
      return;
    }
    const s = this.schluessel();
    const neu = offen ? [...this.gemerkt(), s] : this.gemerkt().filter((x) => x !== s);
    this.gemerkt.set(neu);
    try {
      localStorage.setItem(DEAKTIVIERT_SCHLUESSEL, JSON.stringify(neu));
    } catch {
      // Speicher voll oder gesperrt: dann eben nicht gemerkt.
    }
  }
}
