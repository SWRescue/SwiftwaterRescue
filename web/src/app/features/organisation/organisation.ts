import { ChangeDetectionStrategy, Component, effect, inject, input } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { fehlerSchluessel } from '../../core/fehler';
import { OrganisationKontext } from './organisation-kontext';
import { Meldung } from '../../shared/meldung/meldung';
import { Alarm } from '../../core/echtzeit/alarm';
import { EchtzeitService } from '../../core/echtzeit/echtzeit.service';

/** Rahmen der Verwaltung einer Organisation mit den Bereichen, die die eigenen Rechte erlauben. */
@Component({
  selector: 'sw-organisation',
  imports: [TranslocoDirective, RouterLink, RouterLinkActive, RouterOutlet, Meldung, Alarm],
  providers: [OrganisationKontext],
  template: `
    <main *transloco="let t" class="seite breit">
      @let rechte = kontext.meineRechte;
      @if (rechte.error()) {
        <sw-meldung>{{ t(fehler(rechte.error())) }}</sw-meldung>
      } @else if (rechte.hasValue()) {
        <h1 translate="no">{{ rechte.value().name }}</h1>
        <nav class="reiter" [attr.aria-label]="t('organisation.bereiche')">
          <a routerLink="." [routerLinkActiveOptions]="{ exact: true }" routerLinkActive="aktiv">
            {{ t('organisation.uebersicht') }}
          </a>
          <a routerLink="einsaetze" routerLinkActive="aktiv" data-test="nav-einsaetze">{{
            t('einsatz.titel')
          }}</a>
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
          @if (gruppen()) {
            <a routerLink="gruppen" routerLinkActive="aktiv">{{ t('gruppen.titel') }}</a>
          }
          @if (abwesenheiten()) {
            <a routerLink="abwesenheiten" routerLinkActive="aktiv">{{
              t('verfuegbarkeit.verwaltung_titel')
            }}</a>
          }
          @if (ausbildung()) {
            <a routerLink="ausbildung" routerLinkActive="aktiv">{{ t('ausbildung.titel') }}</a>
          }
          @if (einstellungen()) {
            <a routerLink="einstellungen" routerLinkActive="aktiv">{{
              t('einstellungen.titel')
            }}</a>
          }
          @if (einsatz()) {
            <a routerLink="einsatztypen" routerLinkActive="aktiv">{{ t('einsatztyp.titel') }}</a>
            <a routerLink="einsatzkraefte" routerLinkActive="aktiv">{{
              t('einsatzkraefte.titel')
            }}</a>
            <a routerLink="vorlagen-externe" routerLinkActive="aktiv">{{ t('vorlage.titel') }}</a>
          }
          @if (einsatz() || einstellungen()) {
            <a routerLink="funktionen" routerLinkActive="aktiv">{{ t('funktion.titel') }}</a>
          }
          @if (karte() || geo()) {
            <a routerLink="standorte" routerLinkActive="aktiv">{{ t('standorte.titel') }}</a>
          }
          @if (karte() || einstellungen() || geo()) {
            <a routerLink="lage" routerLinkActive="aktiv">{{ t('lageeinstellungen.titel') }}</a>
          }
          @if (karte() || einstellungen()) {
            <a routerLink="sicherheit" routerLinkActive="aktiv">{{
              t('sicherheitseinstellungen.titel')
            }}</a>
          }
          @if (applog()) {
            <a routerLink="applog" routerLinkActive="aktiv">{{ t('applog.titel') }}</a>
          }
          <a routerLink="kalender" routerLinkActive="aktiv">{{ t('kalender.titel') }}</a>
        </nav>
        <router-outlet />
        <sw-alarm [mandant]="mandant()" />
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </main>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Organisation {
  protected readonly kontext = inject(OrganisationKontext);
  private readonly echtzeit = inject(EchtzeitService);
  protected readonly benutzer = this.kontext.darf('users');
  protected readonly rollen = this.kontext.darf('uroles');
  protected readonly gruppen = this.kontext.darf('groups');
  protected readonly abwesenheiten = this.kontext.darf('avail');
  protected readonly ausbildung = this.kontext.darf('skills');
  protected readonly einstellungen = this.kontext.darf('cfg_func');
  protected readonly applog = this.kontext.darf('applog');
  protected readonly einsatz = this.kontext.darf('cfg_inc');
  protected readonly karte = this.kontext.darf('cfg_map');
  protected readonly geo = this.kontext.darf('geo');

  /** Kennung der Organisation aus der Adresse. */
  readonly mandant = input.required<string>();

  constructor() {
    effect(() => this.kontext.kennung.set(this.mandant()));
    // Echtzeit erst nach bestätigter Mitgliedschaft (sonst lehnt der Hub ab).
    effect(() => {
      if (this.kontext.meineRechte.hasValue()) {
        void this.echtzeit.verbinden(this.mandant());
      }
    });
  }

  protected readonly fehler = fehlerSchluessel;
}
