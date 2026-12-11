import { HttpErrorResponse, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';

/** Kennung der Organisation im Demo-Modus; echte Kennungen enthalten keinen Unterstrich am Anfang. */
export const DEMO_MANDANT = '_demo';

/** Antwort des Demo-Servers: Status und Inhalt. */
export interface DemoAntwort {
  status: number;
  body: unknown;
}

/** Bearbeitet eine Anfrage im Browser; `null` = nicht im Demo. */
export type DemoBearbeiter = (methode: string, pfad: string, body: unknown) => DemoAntwort | null;

/**
 * Demo-Modus (DM-01, DM-03): Solange er aktiv ist, beantwortet der Demo-Server im Browser alle Anfragen der
 * Demo-Organisation und die allgemeinen Abfragen der Einsatz-App. Nichts davon geht an den Server.
 */
@Injectable({ providedIn: 'root' })
export class DemoModus {
  readonly aktiv = signal(false);
  /** Eigene Kennung im Demo (sonst die angemeldete Person). */
  readonly ichId = signal<string | null>(null);
  /** Angemeldet holt das Demo das Gewässernetz wie die echte App über den Server (DM-03). */
  readonly ueberServer = signal(false);
  bearbeiter: DemoBearbeiter | null = null;
}

/** Allgemeine Routen (ohne Organisation), die der Demo-Server während des Demos selbst beantwortet. */
const ALLGEMEIN = /^\/api\/konto\/rechte/;
/** Geodaten: ohne Anmeldung vom Demo-Server (Abfrage direkt bei Overpass), angemeldet über den Server. */
const GEODATEN = /^\/api\/geodaten\//;

/** Pfad einer Anfrage ohne Basisadresse und Abfrage. */
export function demoPfad(url: string): string {
  const u = new URL(url, 'http://x');
  return u.pathname + u.search;
}

/** Leitet Anfragen der Demo-Organisation an den Demo-Server im Browser (DM-01, DM-03). */
export const demoInterceptor: HttpInterceptorFn = (req, next) => {
  const demo = inject(DemoModus);
  const pfad = demoPfad(req.urlWithParams);
  const nurPfad = pfad.split('?')[0];
  const eigen = nurPfad.startsWith(`/api/t/${DEMO_MANDANT}/`);
  const allgemein =
    demo.aktiv() && (ALLGEMEIN.test(nurPfad) || (GEODATEN.test(nurPfad) && !demo.ueberServer()));
  if (!eigen && !allgemein) {
    return next(req);
  }
  return new Observable((beobachter) => {
    // Asynchron wie eine echte Antwort, damit die Oberfläche ihre Zwischenzustände durchläuft.
    const zeit = setTimeout(() => {
      const a = demo.bearbeiter?.(req.method, pfad, req.body) ?? {
        status: 404,
        body: { code: 'demo.nicht_verfuegbar' },
      };
      if (a.status >= 400) {
        beobachter.error(
          new HttpErrorResponse({ status: a.status, error: a.body, url: req.urlWithParams }),
        );
      } else {
        beobachter.next(
          new HttpResponse({ status: a.status, body: a.body, url: req.urlWithParams }),
        );
        beobachter.complete();
      }
    }, 30);
    return () => clearTimeout(zeit);
  });
};
