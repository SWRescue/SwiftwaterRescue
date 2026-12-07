import { ChangeDetectionStrategy, Component, effect, inject, input } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { fehlerSchluessel } from '../../core/fehler';
import { OrganisationKontext } from './organisation-kontext';

/** Rahmen der Verwaltung einer Organisation mit den Bereichen, die die eigenen Rechte erlauben. */
@Component({
  selector: 'sw-organisation',
  imports: [TranslocoDirective, RouterLink, RouterLinkActive, RouterOutlet],
  providers: [OrganisationKontext],
  template: `
    <main *transloco="let t" class="seite breit">
      @let rechte = kontext.meineRechte;
      @if (rechte.error()) {
        <p class="fehler" role="alert">{{ t(fehler(rechte.error())) }}</p>
      } @else if (rechte.hasValue()) {
        <h1 translate="no">{{ rechte.value().name }}</h1>
        <nav class="knoepfe" [attr.aria-label]="t('organisation.bereiche')">
          <a routerLink="." [routerLinkActiveOptions]="{ exact: true }" routerLinkActive="aktiv">
            {{ t('organisation.uebersicht') }}
          </a>
          @if (benutzer()) {
            <a routerLink="mitglieder" routerLinkActive="aktiv">{{
              t('organisation.mitglieder')
            }}</a>
          }
          @if (benutzer() || rollen()) {
            <a routerLink="rollen" routerLinkActive="aktiv">{{ t('organisation.rollen') }}</a>
          }
          @if (benutzer()) {
            <a routerLink="richtlinie" routerLinkActive="aktiv">{{
              t('organisation.richtlinie')
            }}</a>
          }
        </nav>
        <router-outlet />
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </main>
  `,
  styles: `
    .aktiv {
      font-weight: 600;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Organisation {
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly benutzer = this.kontext.darf('users');
  protected readonly rollen = this.kontext.darf('uroles');

  /** Kennung der Organisation aus der Adresse. */
  readonly mandant = input.required<string>();

  constructor() {
    effect(() => this.kontext.kennung.set(this.mandant()));
  }

  protected readonly fehler = fehlerSchluessel;
}
