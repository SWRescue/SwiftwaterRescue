import { Routes } from '@angular/router';
import { abgemeldet, angemeldet, plattformAdministration } from './core/anmeldung/waechter';
import { aenderungenVerlassen } from './shared/verwaltung/aenderungen';

// Bereiche werden nachgeladen (ADR 0010): einsatz, verwaltung, kalender, meine-einsaetze, oeffentlich, demo, gast, hilfe
const basis: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./features/start/start').then((m) => m.Start),
  },
  {
    path: 'anmelden',
    canMatch: [abgemeldet],
    loadComponent: () => import('./features/anmeldung/anmelden').then((m) => m.Anmelden),
  },
  {
    path: 'passwort-vergessen',
    canMatch: [abgemeldet],
    loadComponent: () =>
      import('./features/anmeldung/passwort-vergessen').then((m) => m.PasswortVergessen),
  },
  {
    // Ohne Wächter: Der Link aus der E-Mail gilt auch, wenn im Browser noch jemand angemeldet ist.
    path: 'passwort-neu',
    loadComponent: () => import('./features/anmeldung/passwort-neu').then((m) => m.PasswortNeu),
  },
  {
    path: 'konto',
    canMatch: [angemeldet],
    loadComponent: () => import('./features/konto/konto').then((m) => m.Konto),
  },
  {
    path: 'plattform',
    canMatch: [angemeldet, plattformAdministration],
    loadComponent: () => import('./features/plattform/plattform').then((m) => m.Plattform),
  },
  {
    // Funk für Externe (FK-10): ohne Anmeldung, der Token im Link ist der Zugang.
    path: 'gast/funk/:mandant/:token',
    loadComponent: () => import('./features/funk/gast-funk').then((m) => m.GastFunk),
  },
  {
    path: 'gast/dokumente/:mandant/:token',
    loadComponent: () => import('./features/dokumente/gast-dokument').then((m) => m.GastDokument),
  },
  {
    // Öffentliche Ansicht eines Einsatzes (OE-01): ohne Anmeldung, der Token im Link ist der Zugang.
    path: 'oeffentlich/:mandant/:token',
    loadComponent: () => import('./features/oeffentlich/oeffentlich').then((m) => m.Oeffentlich),
  },
  {
    // Demo-Modus (DM-01–DM-07): ohne Anmeldung, alles im Browser.
    path: 'demo',
    loadComponent: () => import('./features/demo/demo').then((m) => m.Demo),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'einsaetze' },
      {
        path: 'einsaetze',
        loadComponent: () => import('./features/einsatz/einsaetze').then((m) => m.Einsaetze),
      },
      {
        // Karte ohne laufenden Einsatz (KA-10, MB-05).
        path: 'karte',
        loadComponent: () =>
          import('./features/lage/uebersichtskarte').then((m) => m.Uebersichtskarte),
      },
      {
        path: 'einsaetze/:id',
        loadComponent: () => import('./features/einsatz/lagekarte').then((m) => m.Lagekarte),
      },
    ],
  },
  {
    // Bedienungsanleitung ohne Anmeldung (BA-01).
    path: 'hilfe',
    loadComponent: () => import('./features/hilfe/hilfe').then((m) => m.Hilfe),
  },
  {
    path: 'hilfe/:kapitel',
    loadComponent: () => import('./features/hilfe/hilfe').then((m) => m.Hilfe),
  },
  {
    // Impressum, Lizenzen und Datenschutz (RC-01): ohne Anmeldung, allgemein oder je Organisation.
    path: 'rechtliches',
    loadComponent: () => import('./features/rechtliches/rechtliches').then((m) => m.Rechtliches),
  },
  {
    path: 'rechtliches/:mandant',
    loadComponent: () => import('./features/rechtliches/rechtliches').then((m) => m.Rechtliches),
  },
  {
    path: 'o/:mandant',
    canMatch: [angemeldet],
    loadComponent: () => import('./features/organisation/organisation').then((m) => m.Organisation),
    children: [
      {
        path: '',
        loadComponent: () =>
          import('./features/organisation/uebersicht').then((m) => m.OrganisationUebersicht),
      },
      {
        path: 'einsaetze',
        loadComponent: () => import('./features/einsatz/einsaetze').then((m) => m.Einsaetze),
      },
      {
        // Karte ohne laufenden Einsatz (KA-10, MB-05).
        path: 'karte',
        loadComponent: () =>
          import('./features/lage/uebersichtskarte').then((m) => m.Uebersichtskarte),
      },
      {
        path: 'einsaetze/:id',
        loadComponent: () => import('./features/einsatz/lagekarte').then((m) => m.Lagekarte),
      },
      {
        path: 'mitglieder',
        loadComponent: () => import('./features/organisation/mitglieder').then((m) => m.Mitglieder),
      },
      {
        path: 'rollen',
        loadComponent: () => import('./features/organisation/rollen').then((m) => m.Rollen),
      },
      {
        path: 'gruppen',
        loadComponent: () => import('./features/organisation/gruppen').then((m) => m.Gruppen),
      },
      {
        path: 'abwesenheiten',
        loadComponent: () =>
          import('./features/organisation/abwesenheiten').then((m) => m.Abwesenheiten),
      },
      {
        path: 'ausbildung',
        loadComponent: () => import('./features/organisation/ausbildung').then((m) => m.Ausbildung),
      },
      {
        path: 'einstellungen',
        loadComponent: () =>
          import('./features/organisation/einstellungen').then((m) => m.Einstellungen),
      },
      {
        path: 'direktanruf',
        loadComponent: () =>
          import('./features/organisation/direktanruf').then((m) => m.Direktanruf),
      },
      {
        path: 'einsatztypen',
        loadComponent: () =>
          import('./features/einsatzkonfiguration/einsatztypen').then((m) => m.Einsatztypen),
      },
      {
        path: 'funktionen',
        loadComponent: () =>
          import('./features/einsatzkonfiguration/funktionen').then((m) => m.Funktionen),
      },
      {
        path: 'einsatzkraefte',
        loadComponent: () =>
          import('./features/einsatzkonfiguration/einsatzkraefte').then((m) => m.Einsatzkraefte),
      },
      {
        path: 'vorlagen-externe',
        loadComponent: () =>
          import('./features/einsatzkonfiguration/vorlagen-externe').then((m) => m.VorlagenExterne),
      },
      {
        path: 'status',
        loadComponent: () =>
          import('./features/einsatzkonfiguration/status-einstellungen').then(
            (m) => m.StatusEinstellungen,
          ),
      },
      {
        path: 'standorte',
        loadComponent: () =>
          import('./features/lage-verwaltung/standorte').then((m) => m.FesteStandorte),
      },
      {
        path: 'fahrzeuge',
        loadComponent: () =>
          import('./features/mittel-verwaltung/fahrzeuge').then((m) => m.Fahrzeugverwaltung),
      },
      {
        path: 'maengel',
        loadComponent: () => import('./features/mittel-verwaltung/maengel').then((m) => m.Maengel),
      },
      {
        path: 'lage',
        loadComponent: () =>
          import('./features/lage-verwaltung/lage-einstellungen').then((m) => m.LageEinstellungen),
      },
      {
        path: 'sicherheit',
        loadComponent: () =>
          import('./features/sicherheit-verwaltung/sicherheit-einstellungen').then(
            (m) => m.SicherheitEinstellungen,
          ),
      },
      {
        path: 'konnektivitaet',
        loadComponent: () =>
          import('./features/kommunikation-verwaltung/konnektivitaet').then(
            (m) => m.Konnektivitaet,
          ),
      },
      {
        path: 'erreichbarkeit',
        loadComponent: () =>
          import('./features/kommunikation-verwaltung/erreichbarkeit').then(
            (m) => m.Erreichbarkeit,
          ),
      },
      {
        path: 'dokumente',
        loadComponent: () => import('./features/dokumente/ablage').then((m) => m.Ablage),
      },
      {
        path: 'ablage',
        loadComponent: () =>
          import('./features/dokumente/ablage-verwaltung').then((m) => m.AblageVerwaltung),
      },
      {
        path: 'fotos',
        loadComponent: () =>
          import('./features/dokumente/foto-einstellungen').then((m) => m.FotoEinstellungen),
      },
      {
        path: 'checklisten',
        loadComponent: () =>
          import('./features/checklisten/checklisten-verwaltung').then(
            (m) => m.ChecklistenVerwaltung,
          ),
      },
      {
        path: 'planungen',
        loadComponent: () =>
          import('./features/planungen/planungen-verwaltung').then((m) => m.PlanungenVerwaltung),
      },
      {
        path: 'konzepte',
        loadComponent: () =>
          import('./features/konzepte/konzepte-verwaltung').then((m) => m.KonzepteVerwaltung),
      },
      {
        path: 'rechtliches',
        loadComponent: () =>
          import('./features/rechtliches/rechtliches-verwaltung').then(
            (m) => m.RechtlichesVerwaltung,
          ),
      },
      {
        path: 'partner',
        loadComponent: () =>
          import('./features/foederation/partner-verwaltung').then((m) => m.PartnerVerwaltung),
      },
      {
        path: 'assistent',
        loadComponent: () =>
          import('./features/assistent/assistent-verwaltung').then((m) => m.AssistentVerwaltung),
      },
      {
        path: 'datenschutz',
        loadComponent: () =>
          import('./features/datenschutz/datenschutz-verwaltung').then(
            (m) => m.DatenschutzVerwaltung,
          ),
      },
      {
        path: 'aufzeichnungen',
        loadComponent: () =>
          import('./features/auswertung/aufzeichnungen').then((m) => m.Aufzeichnungen),
      },
      {
        path: 'aufzeichnungen/:id',
        loadComponent: () =>
          import('./features/auswertung/replay-ansicht').then((m) => m.ReplayAnsicht),
      },
      {
        path: 'statistik',
        loadComponent: () => import('./features/auswertung/statistik').then((m) => m.Statistik),
      },
      {
        path: 'reviews/:id',
        loadComponent: () => import('./features/auswertung/review').then((m) => m.Review),
      },
      {
        path: 'review-einrichtung',
        loadComponent: () =>
          import('./features/auswertung/review-einrichtung').then((m) => m.ReviewEinrichtung),
      },
      {
        path: 'einsicht',
        loadComponent: () =>
          import('./features/auswertung/einsicht-verwaltung').then((m) => m.EinsichtVerwaltung),
      },
      {
        path: 'anonymisierung',
        loadComponent: () =>
          import('./features/auswertung/anonymisierung-verwaltung').then(
            (m) => m.AnonymisierungVerwaltung,
          ),
      },
      {
        path: 'meine-einsaetze',
        loadComponent: () =>
          import('./features/auswertung/meine-einsaetze').then((m) => m.MeineEinsaetze),
      },
      {
        path: 'meine-einsaetze/:id/review',
        data: { meine: true },
        loadComponent: () => import('./features/auswertung/review').then((m) => m.Review),
      },
      {
        path: 'meine-einsaetze/:id',
        data: { meine: true },
        loadComponent: () =>
          import('./features/auswertung/replay-ansicht').then((m) => m.ReplayAnsicht),
      },
      {
        path: 'versionen',
        loadComponent: () => import('./features/organisation/versionen').then((m) => m.Versionen),
      },
      {
        path: 'applog',
        loadComponent: () => import('./features/organisation/applog').then((m) => m.Applog),
      },
      {
        path: 'kalender',
        loadComponent: () => import('./features/organisation/kalender').then((m) => m.Kalender),
      },
      {
        path: 'richtlinie',
        loadComponent: () => import('./features/organisation/richtlinie').then((m) => m.Richtlinie),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];

/** Alle Bereiche einer Organisation fragen bei ungespeicherten Änderungen nach (VW-11). */
export const routes: Routes = basis.map((r) =>
  r.path === 'o/:mandant'
    ? {
        ...r,
        children: r.children?.map((k) => ({
          ...k,
          canDeactivate: [...(k.canDeactivate ?? []), aenderungenVerlassen],
        })),
      }
    : r,
);
