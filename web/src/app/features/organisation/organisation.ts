import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  resource,
} from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { fehlerSchluessel } from '../../core/fehler';
import { OrganisationKontext } from './organisation-kontext';
import { Meldung } from '../../shared/meldung/meldung';
import { Alarm } from '../../core/echtzeit/alarm';
import { Versionszeile } from '../../shared/version/versionszeile';
import { EchtzeitService } from '../../core/echtzeit/echtzeit.service';
import { Api } from '../../core/api/generiert/api';
import { faelligkeitenAusfuehren } from '../../core/api/generiert/fn/kommunikation/faelligkeiten-ausfuehren';
import { rechtlicheSeiteAbfragen } from '../../core/api/generiert/fn/verwaltung/rechtliche-seite-abfragen';

/** Abstand, in dem offene Seiten fällige Arbeiten anstossen (IMAP-Abruf, stiller Test, Probealarm; ADR 0022). */
export const FAELLIGKEITEN_MS = 60_000;

/** Rahmen der Verwaltung einer Organisation mit den Bereichen, die die eigenen Rechte erlauben. */
@Component({
  selector: 'sw-organisation',
  imports: [
    TranslocoDirective,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    Meldung,
    Alarm,
    Versionszeile,
  ],
  providers: [OrganisationKontext],
  template: `
    <main *transloco="let t" class="seite breit">
      @let rechte = kontext.meineRechte;
      @if (rechte.error()) {
        <sw-meldung>{{ t(fehler(rechte.error())) }}</sw-meldung>
      } @else if (rechte.hasValue()) {
        <div class="org-kopf">
          @if (logo(); as l) {
            <img class="org-logo" [src]="l" alt="" data-test="org-logo" />
          }
          <h1 translate="no">{{ rechte.value().name }}</h1>
        </div>
        <nav class="reiter" [attr.aria-label]="t('organisation.bereiche')">
          <a routerLink="." [routerLinkActiveOptions]="{ exact: true }" routerLinkActive="aktiv">
            {{ t('organisation.uebersicht') }}
          </a>
          <a routerLink="einsaetze" routerLinkActive="aktiv" data-test="nav-einsaetze">{{
            t('einsatz.titel')
          }}</a>
          <a routerLink="dokumente" routerLinkActive="aktiv" data-test="nav-dokumente">{{
            t('dokumente.titel')
          }}</a>
          <a
            routerLink="meine-einsaetze"
            routerLinkActive="aktiv"
            data-test="nav-meine-einsaetze"
            >{{ t('meine_einsaetze.titel') }}</a
          >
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
            <a routerLink="status" routerLinkActive="aktiv">{{ t('statuseinstellungen.titel') }}</a>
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
          @if (konnektivitaet()) {
            <a routerLink="konnektivitaet" routerLinkActive="aktiv">{{
              t('konnektivitaet.titel')
            }}</a>
          }
          @if (erreichbarkeit()) {
            <a routerLink="erreichbarkeit" routerLinkActive="aktiv">{{
              t('erreichbarkeit.titel')
            }}</a>
          }
          @if (checklisten()) {
            <a routerLink="checklisten" routerLinkActive="aktiv" data-test="nav-checklisten">{{
              t('checklisten.titel')
            }}</a>
          }
          @if (planungen()) {
            <a routerLink="planungen" routerLinkActive="aktiv" data-test="nav-planungen">{{
              t('planungen.titel')
            }}</a>
          }
          @if (konzepte()) {
            <a routerLink="konzepte" routerLinkActive="aktiv" data-test="nav-konzepte">{{
              t('konzepte.titel')
            }}</a>
          }
          @if (dokumente()) {
            <a routerLink="ablage" routerLinkActive="aktiv">{{ t('ablageverwaltung.titel') }}</a>
          }
          @if (einstellungen()) {
            <a routerLink="fotos" routerLinkActive="aktiv">{{ t('fotoeinstellungen.titel') }}</a>
          }
          @if (statistik()) {
            <a routerLink="statistik" routerLinkActive="aktiv" data-test="nav-statistik">{{
              t('statistik.titel')
            }}</a>
          }
          @if (reviewEinrichtung()) {
            <a
              routerLink="review-einrichtung"
              routerLinkActive="aktiv"
              data-test="nav-review-einrichtung"
              >{{ t('review.einrichtung') }}</a
            >
          }
          @if (einsicht()) {
            <a routerLink="einsicht" routerLinkActive="aktiv" data-test="nav-einsicht">{{
              t('einsicht.titel')
            }}</a>
          }
          @if (anonymisierung()) {
            <a
              routerLink="anonymisierung"
              routerLinkActive="aktiv"
              data-test="nav-anonymisierung"
              >{{ t('anonymisierung.titel') }}</a
            >
          }
          @if (aufzeichnungen()) {
            <a
              routerLink="aufzeichnungen"
              routerLinkActive="aktiv"
              data-test="nav-aufzeichnungen"
              >{{ t('aufzeichnung.verwaltung') }}</a
            >
          }
          @if (rechtliches()) {
            <a routerLink="rechtliches" routerLinkActive="aktiv" data-test="nav-rechtliches">{{
              t('rechtliches.verwaltung')
            }}</a>
          }
          @if (datenschutz()) {
            <a routerLink="datenschutz" routerLinkActive="aktiv" data-test="nav-datenschutz">{{
              t('datenschutz.titel')
            }}</a>
          }
          @if (konnektivitaet()) {
            <a routerLink="partner" routerLinkActive="aktiv" data-test="nav-partner">{{
              t('foederation.titel')
            }}</a>
          }
          @if (assistent()) {
            <a routerLink="assistent" routerLinkActive="aktiv" data-test="nav-assistent">{{
              t('assistent.titel')
            }}</a>
          }
          @if (versionen()) {
            <a routerLink="versionen" routerLinkActive="aktiv" data-test="nav-versionen">{{
              t('versionen.titel')
            }}</a>
          }
          @if (applog()) {
            <a routerLink="applog" routerLinkActive="aktiv">{{ t('applog.titel') }}</a>
          }
          <a routerLink="kalender" routerLinkActive="aktiv">{{ t('kalender.titel') }}</a>
        </nav>
        <router-outlet />
        <sw-alarm [mandant]="mandant()" />
        <footer class="org-fuss">
          <a [routerLink]="['/rechtliches', mandant()]" data-test="link-rechtliches">{{
            t('rechtliches.titel')
          }}</a>
          <sw-versionszeile [neuigkeiten]="true" />
        </footer>
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </main>
  `,
  styles: `
    .org-kopf {
      display: flex;
      gap: 0.75rem;
      align-items: center;
    }
    .org-logo {
      max-height: 3rem;
      max-width: 9rem;
      background: #fff;
      padding: 0.2rem;
      border-radius: 0.25rem;
    }
    .org-fuss {
      margin-top: 2rem;
      font-size: 0.85rem;
    }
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
  protected readonly versionen = this.kontext.darf('versions');
  protected readonly aufzeichnungen = this.kontext.darf('stats');
  private readonly reviewsErstellen = this.kontext.darf('aar');
  private readonly reviewsFreigeben = this.kontext.darf('aar_rel');
  private readonly archiv = this.kontext.darf('archive');
  /** Statistik, After Action Reviews oder Einsatzarchiv (LO-02, LO-13, LO-22). */
  protected readonly statistik = computed(
    () =>
      this.aufzeichnungen() || this.reviewsErstellen() || this.reviewsFreigeben() || this.archiv(),
  );
  protected readonly reviewEinrichtung = this.kontext.darf('aar_cfg');
  protected readonly einsicht = this.kontext.darf('cfg_my');
  protected readonly anonymisierung = this.kontext.darf('anon');
  protected readonly rechtliches = this.kontext.darf('legal');
  private readonly datenschutzAuszug = this.kontext.darf('dsar');
  private readonly datenschutzExport = this.kontext.darf('dsar_org');
  protected readonly datenschutz = computed(
    () => this.datenschutzAuszug() || this.datenschutzExport(),
  );
  protected readonly einsatz = this.kontext.darf('cfg_inc');
  protected readonly karte = this.kontext.darf('cfg_map');
  protected readonly geo = this.kontext.darf('geo');
  protected readonly konnektivitaet = this.kontext.darf('cfg_conn');
  protected readonly erreichbarkeit = this.kontext.darf('reach');
  protected readonly dokumente = this.kontext.darf('docs');
  protected readonly checklisten = this.kontext.darf('checks');
  protected readonly planungen = this.kontext.darf('ex_plan');
  protected readonly konzepte = this.kontext.darf('concepts');
  protected readonly assistent = this.kontext.darf('cfg_ai');

  /** Kennung der Organisation aus der Adresse. */
  readonly mandant = input.required<string>();

  private readonly api = inject(Api);
  private readonly rechtlicheSeite = resource({
    params: () => this.mandant(),
    loader: ({ params: mandant }) => this.api.invoke(rechtlicheSeiteAbfragen, { mandant }),
  });

  /** Logo der Organisation (RC-06), nur als Bild. */
  protected readonly logo = computed(() => {
    const l = this.rechtlicheSeite.value()?.angaben.logo;
    return l && /^data:image\/(png|jpeg|webp);base64,/.test(l) ? l : null;
  });

  constructor() {
    effect(() => this.kontext.kennung.set(this.mandant()));
    // Echtzeit erst nach bestätigter Mitgliedschaft (sonst lehnt der Hub ab).
    effect(() => {
      if (this.kontext.meineRechte.hasValue()) {
        void this.echtzeit.verbinden(this.mandant());
      }
    });
    // Ohne Dauerprozess beim Hosting stossen offene Seiten die fälligen Arbeiten an; der Server sperrt Doppelläufe.
    const api = this.api;
    const zeitgeber = setInterval(() => {
      if (document.visibilityState === 'visible' && this.kontext.meineRechte.hasValue()) {
        api.invoke(faelligkeitenAusfuehren, { mandant: this.mandant() }).catch(() => undefined);
      }
    }, FAELLIGKEITEN_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(zeitgeber));
  }

  protected readonly fehler = fehlerSchluessel;
}
