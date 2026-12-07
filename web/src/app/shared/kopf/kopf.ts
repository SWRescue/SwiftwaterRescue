import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { Sprachwahl } from '../sprachwahl/sprachwahl';

/** Kopfzeile: Anwendung, Navigation des angemeldeten Kontos, Sprache. */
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
        <sw-sprachwahl />
      </nav>
    </header>
  `,
  styles: `
    .kopf {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem 1rem;
      align-items: center;
      justify-content: space-between;
      padding: 0.5rem 1rem;
      border-bottom: 1px solid var(--sw-rand);
    }
    .marke {
      font-weight: 600;
      color: inherit;
      text-decoration: none;
    }
    nav {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem 1rem;
      align-items: center;
    }
    .aktiv {
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Kopf {
  protected readonly sitzung = inject(SitzungService);
  private readonly router = inject(Router);

  protected async abmelden(): Promise<void> {
    await this.sitzung.abmelden();
    await this.router.navigate(['/anmelden']);
  }
}
