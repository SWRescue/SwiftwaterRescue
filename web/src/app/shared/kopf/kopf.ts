import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs';
import { NavigationEnd, Router, RouterLink, RouterLinkActive } from '@angular/router';
import { hilfeZiel } from '../../features/hilfe/hilfe-ziel';
import { TranslocoDirective } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { Sprachwahl } from '../sprachwahl/sprachwahl';
import { FarbschemaService } from '../farbschema/farbschema.service';

/** Kopfzeile: Anwendung, Navigation des angemeldeten Kontos, Farbschema (FS-02) und Sprache. */
@Component({
  selector: 'sw-kopf',
  imports: [TranslocoDirective, RouterLink, RouterLinkActive, Sprachwahl],
  template: `
    <header *transloco="let t" class="kopf">
      <a routerLink="/" class="marke">{{ t('allgemein.anwendung') }}</a>
      <nav [attr.aria-label]="t('kopf.navigation')">
        @if (sitzung.ich(); as ich) {
          <a routerLink="/konto" routerLinkActive="aktiv" translate="no">{{ ich.name }}</a>
          @if (ich.istPlattformAdministrator) {
            <a routerLink="/plattform" routerLinkActive="aktiv">{{ t('kopf.plattform') }}</a>
          }
          <button type="button" (click)="abmelden()" data-test="abmelden">
            {{ t('kopf.abmelden') }}
          </button>
        } @else if (sitzung.bereit()) {
          <a routerLink="/anmelden">{{ t('kopf.anmelden') }}</a>
        }
        <a
          class="hilfe"
          [routerLink]="['/hilfe', hilfe().kapitel]"
          [fragment]="hilfe().anker"
          [attr.aria-label]="t('hilfe.titel')"
          [title]="t('hilfe.titel')"
          data-test="hilfe"
          >?</a
        >
        <button
          type="button"
          class="schema"
          (click)="farbschema.umschalten()"
          [attr.aria-label]="t(farbschema.hell() ? 'farbschema.zu_dunkel' : 'farbschema.zu_hell')"
          [title]="t(farbschema.hell() ? 'farbschema.zu_dunkel' : 'farbschema.zu_hell')"
          data-test="farbschema"
        >
          {{ farbschema.hell() ? '🌙' : '☀️' }}
        </button>
        <sw-sprachwahl />
      </nav>
    </header>
  `,
  styles: `
    /* Kopfzeile wie in der Verwaltung der PHP-Version: bleibt beim Scrollen oben */
    .kopf {
      position: sticky;
      top: 0;
      z-index: 10;
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem 1rem;
      align-items: center;
      padding: 0.6rem 1rem;
      background: var(--bg);
      border-bottom: 1px solid var(--line);
    }
    .marke {
      flex: 1 1 12rem;
      display: inline-flex;
      align-items: center;
      gap: 0.5rem;
      font-size: 1.15rem;
      font-weight: 600;
      color: inherit;
      text-decoration: none;
    }
    .marke::before {
      content: '';
      width: 0.75rem;
      height: 0.75rem;
      border-radius: 50%;
      background: var(--alarm);
    }
    nav {
      display: flex;
      flex-wrap: wrap;
      gap: 0.4rem;
      align-items: center;
    }
    nav > a {
      padding: 0.45rem 0.6rem;
      border-radius: 6px;
      color: inherit;
      text-decoration: none;
    }
    nav > a:hover {
      background: var(--hov);
    }
    nav > a.aktiv {
      color: var(--lk);
      font-weight: 600;
    }
    nav > a.hilfe {
      font-weight: 700;
      min-width: 2.2rem;
      text-align: center;
      border: 1px solid var(--line);
    }
    nav > button {
      padding-block: 0.45rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Kopf {
  protected readonly sitzung = inject(SitzungService);
  protected readonly farbschema = inject(FarbschemaService);
  private readonly router = inject(Router);
  /** Kapitel der Anleitung zur aktuellen Seite (BA-03). */
  protected readonly hilfe = toSignal(
    this.router.events.pipe(
      filter((e) => e instanceof NavigationEnd),
      map(() => hilfeZiel(this.router.url)),
    ),
    { initialValue: hilfeZiel(this.router.url) },
  );

  protected async abmelden(): Promise<void> {
    await this.sitzung.abmelden();
    await this.router.navigate(['/anmelden']);
  }
}
