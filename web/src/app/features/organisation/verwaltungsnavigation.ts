import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { filter, map } from 'rxjs';

/** Bereich der Verwaltung: Pfad unter `/o/:mandant`, Titel als Übersetzungsschlüssel, Kategorie. */
export interface Bereich {
  pfad: string;
  titel: string;
  kategorie: Kategorie;
  test?: string;
}

/** Kategorien der Verwaltung in fester Reihenfolge (VW-01); «allgemein» steht ohne Kopf oben. */
export const KATEGORIEN = [
  'allgemein',
  'personen',
  'einsatz',
  'funktionen',
  'karte',
  'auswertung',
  'uebungen',
  'rechtliches',
  'dokumente',
  'konnektivitaet',
  'system',
] as const;
export type Kategorie = (typeof KATEGORIEN)[number];

/** Symbol je Kategorie. */
const SYMBOL: Record<Kategorie, string> = {
  allgemein: '',
  personen: '👥',
  einsatz: '🚨',
  funktionen: '⚙️',
  karte: '🗺️',
  auswertung: '📊',
  uebungen: '🏊',
  rechtliches: '⚖️',
  dokumente: '📁',
  konnektivitaet: '📡',
  system: '🖥️',
};

/** Schlüssel im Gerät für die von Hand aufgeklappten Kategorien (VW-04). */
export const NAV_SCHLUESSEL = 'sw.verwaltung.offen';

interface Gruppe {
  kategorie: Kategorie;
  symbol: string;
  bereiche: Bereich[];
}

/**
 * Navigation der Verwaltung (VW-01, VW-04): Kategorien mit Symbol und Anzahl, einklappbar; die
 * Kategorie des offenen Bereichs ist aufgeklappt, von Hand aufgeklappte merkt sich das Gerät.
 * Kategorien mit einem Bereich sind ein direkter Link; Suche über der Navigation (Enter öffnet den
 * ersten Treffer). Am Handy eine Auswahlliste.
 */
@Component({
  selector: 'sw-verwaltungsnavigation',
  imports: [TranslocoDirective, RouterLink, RouterLinkActive],
  template: `
    <ng-container *transloco="let t">
      <label class="handy">
        <span class="sr">{{ t('organisation.bereiche') }}</span>
        <select (change)="waehlen($any($event.target).value)" data-test="nav-auswahl">
          @for (g of gruppen(); track g.kategorie) {
            <optgroup
              [label]="g.kategorie === 'allgemein' ? '—' : t('verwaltung_nav.' + g.kategorie)"
            >
              @for (b of g.bereiche; track b.pfad) {
                <option [value]="b.pfad" [selected]="b.pfad === aktuell()">{{ t(b.titel) }}</option>
              }
            </optgroup>
          }
        </select>
      </label>
      <nav class="gross" [attr.aria-label]="t('organisation.bereiche')">
        <input
          type="search"
          [placeholder]="t('verwaltung_nav.suchen')"
          [attr.aria-label]="t('verwaltung_nav.suchen')"
          [value]="suche()"
          (input)="suche.set($any($event.target).value)"
          (keydown.enter)="ersterTreffer()"
          data-test="nav-suche"
        />
        @if (suche().trim()) {
          <ul class="treffer">
            @for (b of treffer(); track b.pfad) {
              <li>
                <a [routerLink]="b.pfad" (click)="suche.set('')">{{ t(b.titel) }}</a>
              </li>
            } @empty {
              <li class="leer">{{ t('verwaltung_nav.keine_treffer') }}</li>
            }
          </ul>
        } @else {
          @for (g of gruppen(); track g.kategorie) {
            @if (g.kategorie === 'allgemein' || g.bereiche.length === 1) {
              @for (b of g.bereiche; track b.pfad) {
                <a
                  class="direkt"
                  [routerLink]="b.pfad"
                  routerLinkActive="aktiv"
                  [routerLinkActiveOptions]="{ exact: b.pfad === '.' }"
                  [attr.data-test]="b.test ?? null"
                >
                  @if (g.symbol) {
                    <span aria-hidden="true">{{ g.symbol }}</span>
                  }
                  {{ t(b.titel) }}</a
                >
              }
            } @else {
              <details
                [open]="istOffen(g.kategorie)"
                (toggle)="umschalten(g.kategorie, $any($event.target).open)"
                [attr.data-test]="'kat-' + g.kategorie"
              >
                <summary>
                  <span aria-hidden="true">{{ g.symbol }}</span>
                  {{ t('verwaltung_nav.' + g.kategorie) }}
                  <span class="anzahl">{{ g.bereiche.length }}</span>
                </summary>
                @for (b of g.bereiche; track b.pfad) {
                  <a
                    [routerLink]="b.pfad"
                    routerLinkActive="aktiv"
                    [attr.data-test]="b.test ?? null"
                    >{{ t(b.titel) }}</a
                  >
                }
              </details>
            }
          }
        }
      </nav>
    </ng-container>
  `,
  styles: `
    :host {
      display: block;
    }
    .sr {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip: rect(0 0 0 0);
    }
    .handy select {
      width: 100%;
      font-size: 16px;
      margin-bottom: 1rem;
    }
    .gross {
      display: none;
      position: sticky;
      top: 0.5rem;
      max-height: calc(100vh - 1rem);
      overflow-y: auto;
    }
    @media (min-width: 900px) {
      .handy {
        display: none;
      }
      .gross {
        display: block;
      }
    }
    input[type='search'] {
      width: 100%;
      margin-bottom: 0.5rem;
    }
    a {
      display: block;
      padding: 0.3rem 0.6rem;
      color: inherit;
      text-decoration: none;
      border-radius: 6px;
      &:hover {
        background: var(--hov);
      }
      &.aktiv {
        background: var(--hov);
        font-weight: 600;
        box-shadow: inset 3px 0 var(--ex);
      }
    }
    details a {
      padding-left: 1.8rem;
    }
    summary {
      cursor: pointer;
      padding: 0.3rem 0.6rem;
      border-radius: 6px;
      &:hover {
        background: var(--hov);
      }
    }
    .anzahl {
      float: right;
      font-size: 0.8rem;
      opacity: 0.7;
    }
    .treffer {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .leer {
      padding: 0.3rem 0.6rem;
      opacity: 0.7;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Verwaltungsnavigation {
  /** Bereiche, die die eigenen Rechte erlauben. */
  readonly bereiche = input.required<Bereich[]>();

  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);

  protected readonly suche = signal('');
  private readonly gemerkt = signal<string[]>(NavSpeicher.lesen());

  private readonly url = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => this.router.url),
    ),
    { initialValue: this.router.url },
  );

  /** Pfad des offenen Bereichs (erstes Segment nach `/o/:mandant`), sonst «.». */
  protected readonly aktuell = computed(() => {
    const teile = this.url().split(/[?#]/)[0].split('/');
    return teile[3] || '.';
  });

  protected readonly gruppen = computed<Gruppe[]>(() =>
    KATEGORIEN.map((kategorie) => ({
      kategorie,
      symbol: SYMBOL[kategorie],
      bereiche: this.bereiche().filter((b) => b.kategorie === kategorie),
    })).filter((g) => g.bereiche.length > 0),
  );

  protected readonly treffer = computed(() => {
    const s = this.suche().trim().toLocaleLowerCase();
    return this.bereiche().filter((b) =>
      this.transloco.translate(b.titel).toLocaleLowerCase().includes(s),
    );
  });

  /** Aufgeklappt, wenn von Hand gemerkt oder der offene Bereich darin liegt. */
  protected istOffen(k: Kategorie): boolean {
    return (
      this.gemerkt().includes(k) ||
      this.bereiche().some((b) => b.kategorie === k && b.pfad === this.aktuell())
    );
  }

  protected umschalten(k: Kategorie, offen: boolean): void {
    if (offen === this.istOffen(k)) {
      return;
    }
    const neu = offen ? [...this.gemerkt(), k] : this.gemerkt().filter((x) => x !== k);
    this.gemerkt.set(neu);
    NavSpeicher.schreiben(neu);
  }

  protected ersterTreffer(): void {
    const b = this.treffer()[0];
    if (b) {
      this.suche.set('');
      void this.waehlen(b.pfad);
    }
  }

  protected waehlen(pfad: string): Promise<boolean> {
    const teile = this.url().split(/[?#]/)[0].split('/').slice(0, 3);
    return this.router.navigateByUrl(pfad === '.' ? teile.join('/') : [...teile, pfad].join('/'));
  }
}

/** Gemerkte Kategorien im Gerät. */
const NavSpeicher = {
  lesen(): string[] {
    try {
      const w = JSON.parse(globalThis.localStorage?.getItem(NAV_SCHLUESSEL) ?? '[]') as unknown;
      return Array.isArray(w) ? w.filter((x): x is string => typeof x === 'string') : [];
    } catch {
      return [];
    }
  },
  schreiben(werte: string[]): void {
    globalThis.localStorage?.setItem(NAV_SCHLUESSEL, JSON.stringify(werte));
  },
};
