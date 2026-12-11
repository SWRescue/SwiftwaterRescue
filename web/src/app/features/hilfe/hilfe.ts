import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  afterRenderEffect,
  computed,
  inject,
  input,
  resource,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { markdownZuHtml } from '../../shared/markdown/markdown';
import { Meldung } from '../../shared/meldung/meldung';

/** Kapitel der Bedienungsanleitung in der Reihenfolge des Inhaltsverzeichnisses (BA-01). */
export const KAPITEL = [
  'start',
  'alarm',
  'einsatz',
  'karte',
  'leitung',
  'planung',
  'auswertung',
  'profil',
  'verwaltung',
  'app',
] as const;

interface Geladen {
  readonly html: string;
  readonly deutsch: boolean;
}

/**
 * Bedienungsanleitung ohne Anmeldung (BA-01): Markdown-Kapitel aus `hilfe/<sprache>/<kapitel>.md`; fehlt ein
 * Kapitel in der gewählten Sprache, erscheint das deutsche mit Hinweis (ML-07).
 */
@Component({
  selector: 'sw-hilfe',
  imports: [TranslocoDirective, RouterLink, RouterLinkActive, Meldung],
  template: `
    <main class="hilfe" *transloco="let t">
      <nav class="inhalt" [attr.aria-label]="t('hilfe.inhalt')">
        <h1>{{ t('hilfe.titel') }}</h1>
        <ul>
          @for (k of kapitelListe; track k) {
            <li>
              <a
                [routerLink]="['/hilfe', k]"
                routerLinkActive="aktiv"
                [attr.data-test]="'hilfe-' + k"
              >
                {{ t('hilfe.kapitel.' + k) }}
              </a>
            </li>
          }
        </ul>
      </nav>
      <article class="text" data-test="hilfe-text">
        @if (inhalt.error()) {
          <sw-meldung>{{ t('hilfe.fehlt') }}</sw-meldung>
        } @else if (inhalt.value(); as v) {
          @if (v.deutsch) {
            <sw-meldung art="hinweis">{{ t('hilfe.nur_deutsch') }}</sw-meldung>
          }
          <div [innerHTML]="v.html"></div>
        }
      </article>
    </main>
  `,
  styles: `
    .hilfe {
      display: grid;
      grid-template-columns: minmax(12rem, 16rem) minmax(0, 52rem);
      gap: 2rem;
      padding: 1rem;
    }
    @media (max-width: 760px) {
      .hilfe {
        grid-template-columns: 1fr;
      }
    }
    .inhalt ul {
      list-style: none;
      padding: 0;
    }
    .inhalt a {
      display: block;
      padding: 0.35rem 0.5rem;
      border-radius: 6px;
      color: inherit;
      text-decoration: none;
    }
    .inhalt a.aktiv {
      color: var(--lk);
      font-weight: 600;
      background: var(--hov);
    }
    .text :is(img) {
      max-width: 100%;
      border: 1px solid var(--line);
      border-radius: 8px;
    }
    .text :is(table) {
      border-collapse: collapse;
    }
    .text :is(th, td) {
      border: 1px solid var(--line);
      padding: 0.3rem 0.5rem;
      text-align: left;
    }
    .text :is(.hinweisbox) {
      border-left: 4px solid var(--lk);
      padding: 0.5rem 0.8rem;
      background: var(--hov);
      margin: 1rem 0;
    }
  `,
  // Klicks auf Links im Text (Tastatur löst bei Links ebenfalls click aus).
  host: { '(click)': 'klick($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Hilfe {
  /** Kapitel aus der Route, ohne Angabe die Einführung. */
  readonly kapitel = input<string>();

  private readonly transloco = inject(TranslocoService);
  private readonly router = inject(Router);
  private readonly dokument = inject(DOCUMENT);
  protected readonly kapitelListe = KAPITEL;
  private readonly sprache = toSignal(this.transloco.langChanges$, {
    initialValue: this.transloco.getActiveLang(),
  });

  private readonly gewaehlt = computed(() => {
    const k = this.kapitel();
    return k && (KAPITEL as readonly string[]).includes(k) ? k : 'start';
  });

  protected readonly inhalt = resource({
    params: () => ({ kapitel: this.gewaehlt(), sprache: this.sprache() }),
    loader: async ({ params }): Promise<Geladen> => {
      const laden = async (sprache: string): Promise<string | null> => {
        const antwort = await fetch(`hilfe/${sprache}/${params.kapitel}.md`, { cache: 'no-cache' });
        const art = antwort.headers.get('content-type') ?? '';
        return antwort.ok && !art.includes('html') ? antwort.text() : null;
      };
      const eigen = params.sprache === 'de' ? null : await laden(params.sprache);
      const text = eigen ?? (await laden('de'));
      if (text === null) {
        throw new Error('hilfe.fehlt');
      }
      return {
        html: markdownZuHtml(text, 'hilfe/'),
        deutsch: eigen === null && params.sprache !== 'de',
      };
    },
  });

  constructor() {
    // Nach dem Laden zum Anker der Adresse springen (kontextbezogene Links, BA-03).
    afterRenderEffect(() => {
      if (!this.inhalt.value()) {
        return;
      }
      const anker = this.dokument.location.hash.slice(1);
      if (anker) {
        this.dokument.getElementById(decodeURIComponent(anker))?.scrollIntoView();
      }
    });
  }

  /** Links zwischen Kapiteln im Router öffnen statt neu zu laden. */
  protected klick(ereignis: MouseEvent): void {
    const link = (ereignis.target as HTMLElement | null)?.closest('.text a');
    const ziel = link?.getAttribute('href');
    if (!ziel || ziel.startsWith('https:') || ereignis.ctrlKey || ereignis.metaKey) {
      return;
    }
    ereignis.preventDefault();
    const [kapitel, anker] = ziel.split('#');
    void this.router.navigate(['/hilfe', kapitel || this.gewaehlt()], { fragment: anker });
  }
}
