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
import { RouterLink, RouterOutlet } from '@angular/router';
import { Bereich, Verwaltungsnavigation } from './verwaltungsnavigation';
import { TranslocoDirective } from '@jsverse/transloco';
import { fehlerSchluessel } from '../../core/fehler';
import { OrganisationKontext } from './organisation-kontext';
import { Meldung } from '../../shared/meldung/meldung';
import { Alarm } from '../../core/echtzeit/alarm';
import { Versionszeile } from '../../shared/version/versionszeile';
import { EchtzeitService } from '../../core/echtzeit/echtzeit.service';
import { Api } from '../../core/api/generiert/api';
import { faelligkeitenAusfuehren } from '../../core/api/generiert/fn/kommunikation/faelligkeiten-ausfuehren';
import { Aenderungen } from '../../shared/verwaltung/aenderungen';
import { rechtlicheSeiteAbfragen } from '../../core/api/generiert/fn/verwaltung/rechtliche-seite-abfragen';

/** Abstand, in dem offene Seiten fällige Arbeiten anstossen (IMAP-Abruf, stiller Test, Probealarm; ADR 0022). */
export const FAELLIGKEITEN_MS = 60_000;

/** Rahmen der Verwaltung einer Organisation mit den Bereichen, die die eigenen Rechte erlauben. */
@Component({
  selector: 'sw-organisation',
  imports: [
    TranslocoDirective,
    RouterLink,
    RouterOutlet,
    Verwaltungsnavigation,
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
        <div class="verwaltung">
          <sw-verwaltungsnavigation [bereiche]="bereiche()" />
          <div class="inhalt">
            @if (aenderungen.offen()) {
              <div class="ungespeichert" role="status" data-test="ungespeichert">
                {{ t('verwaltung_aenderungen.leiste') }}
              </div>
            }
            <router-outlet />
          </div>
        </div>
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
    .ungespeichert {
      position: sticky;
      top: 0;
      z-index: 5;
      padding: 0.4rem 0.8rem;
      border-radius: 6px;
      background: var(--warn, #f59e0b);
      color: #000;
    }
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
    .verwaltung {
      display: grid;
      gap: 1.2rem;
    }
    @media (min-width: 900px) {
      .verwaltung {
        grid-template-columns: 15rem minmax(0, 1fr);
        align-items: start;
      }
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
  protected readonly aenderungen = inject(Aenderungen);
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

  /** Bereiche nach Kategorien, soweit die eigenen Rechte sie erlauben (VW-01, VW-02). */
  protected readonly bereiche = computed<Bereich[]>(() => {
    const b: Bereich[] = [];
    const neu = (
      wenn: boolean,
      kategorie: Bereich['kategorie'],
      pfad: string,
      titel: string,
      test?: string,
    ): void => {
      if (wenn) {
        b.push({ pfad, titel, kategorie, test });
      }
    };
    neu(true, 'allgemein', '.', 'organisation.uebersicht');
    neu(true, 'allgemein', 'einsaetze', 'einsatz.titel', 'nav-einsaetze');
    neu(true, 'allgemein', 'dokumente', 'dokumente.titel', 'nav-dokumente');
    neu(true, 'allgemein', 'meine-einsaetze', 'meine_einsaetze.titel', 'nav-meine-einsaetze');
    neu(true, 'allgemein', 'kalender', 'kalender.titel');
    neu(this.benutzer(), 'personen', 'mitglieder', 'organisation.mitglieder');
    neu(this.benutzer() || this.rollen(), 'personen', 'rollen', 'organisation.rollen');
    neu(this.benutzer(), 'personen', 'richtlinie', 'organisation.richtlinie');
    neu(this.gruppen(), 'personen', 'gruppen', 'gruppen.titel');
    neu(this.abwesenheiten(), 'personen', 'abwesenheiten', 'verfuegbarkeit.verwaltung_titel');
    neu(this.ausbildung(), 'personen', 'ausbildung', 'ausbildung.titel');
    neu(this.einsatz(), 'einsatz', 'einsatztypen', 'einsatztyp.titel');
    neu(this.einsatz(), 'einsatz', 'einsatzkraefte', 'einsatzkraefte.titel');
    neu(this.einsatz(), 'einsatz', 'vorlagen-externe', 'vorlage.titel');
    neu(this.einsatz(), 'einsatz', 'status', 'statuseinstellungen.titel');
    neu(this.einsatz(), 'einsatz', 'direktanruf', 'direktanruf.titel');
    neu(this.einsatz() || this.einstellungen(), 'funktionen', 'funktionen', 'funktion.titel');
    neu(this.einstellungen(), 'funktionen', 'einstellungen', 'einstellungen.titel');
    neu(this.einstellungen(), 'funktionen', 'fotos', 'fotoeinstellungen.titel');
    neu(this.assistent(), 'funktionen', 'assistent', 'assistent.titel', 'nav-assistent');
    neu(this.karte() || this.geo(), 'karte', 'standorte', 'standorte.titel');
    neu(this.karte(), 'karte', 'fahrzeuge', 'fahrzeug.titel', 'nav-fahrzeuge');
    neu(
      this.karte() || this.einstellungen() || this.geo(),
      'karte',
      'lage',
      'lageeinstellungen.titel',
    );
    neu(
      this.karte() || this.einstellungen(),
      'karte',
      'sicherheit',
      'sicherheitseinstellungen.titel',
    );
    neu(this.statistik(), 'auswertung', 'statistik', 'statistik.titel', 'nav-statistik');
    neu(
      this.aufzeichnungen(),
      'auswertung',
      'aufzeichnungen',
      'aufzeichnung.verwaltung',
      'nav-aufzeichnungen',
    );
    neu(
      this.reviewEinrichtung(),
      'auswertung',
      'review-einrichtung',
      'review.einrichtung',
      'nav-review-einrichtung',
    );
    neu(this.einsicht(), 'auswertung', 'einsicht', 'einsicht.titel', 'nav-einsicht');
    neu(
      this.anonymisierung(),
      'auswertung',
      'anonymisierung',
      'anonymisierung.titel',
      'nav-anonymisierung',
    );
    neu(this.checklisten(), 'uebungen', 'checklisten', 'checklisten.titel', 'nav-checklisten');
    neu(this.checklisten(), 'uebungen', 'maengel', 'mangel.titel', 'nav-maengel');
    neu(this.planungen(), 'uebungen', 'planungen', 'planungen.titel', 'nav-planungen');
    neu(this.konzepte(), 'uebungen', 'konzepte', 'konzepte.titel', 'nav-konzepte');
    neu(
      this.rechtliches(),
      'rechtliches',
      'rechtliches',
      'rechtliches.verwaltung',
      'nav-rechtliches',
    );
    neu(this.datenschutz(), 'rechtliches', 'datenschutz', 'datenschutz.titel', 'nav-datenschutz');
    neu(this.dokumente(), 'dokumente', 'ablage', 'ablageverwaltung.titel');
    neu(this.konnektivitaet(), 'konnektivitaet', 'konnektivitaet', 'konnektivitaet.titel');
    neu(this.erreichbarkeit(), 'konnektivitaet', 'erreichbarkeit', 'erreichbarkeit.titel');
    neu(this.konnektivitaet(), 'konnektivitaet', 'partner', 'foederation.titel', 'nav-partner');
    neu(this.versionen(), 'system', 'versionen', 'versionen.titel', 'nav-versionen');
    neu(this.applog(), 'system', 'applog', 'applog.titel');
    return b;
  });

  protected readonly fehler = fehlerSchluessel;
}
