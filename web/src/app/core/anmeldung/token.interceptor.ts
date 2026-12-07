import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, from, switchMap, throwError } from 'rxjs';
import { OHNE_TOKEN, SitzungService } from './sitzung.service';

/**
 * Setzt das Zugriffstoken. Meldet der Server «anmeldung.noetig», wird einmal erneuert und die Anfrage
 * wiederholt; scheitert das, ist die Sitzung zu Ende und die Anmeldeseite erscheint.
 */
export const tokenInterceptor: HttpInterceptorFn = (anfrage, weiter) => {
  if (anfrage.context.get(OHNE_TOKEN) || !istApi(anfrage)) {
    return weiter(anfrage);
  }
  const sitzung = inject(SitzungService);
  const router = inject(Router);
  const mitToken = (token: string | null) =>
    token ? anfrage.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : anfrage;

  return from(sitzung.zugriffstoken()).pipe(
    switchMap((token) =>
      weiter(mitToken(token)).pipe(
        catchError((fehler: unknown) => {
          if (!token || !anmeldungNoetig(fehler)) {
            return throwError(() => fehler);
          }
          return from(sitzung.erneuern()).pipe(
            switchMap((erneuert) => {
              if (!erneuert) {
                void router.navigate(['/anmelden']);
                return throwError(() => fehler);
              }
              return from(sitzung.zugriffstoken()).pipe(switchMap((neu) => weiter(mitToken(neu))));
            }),
          );
        }),
      ),
    ),
  );
};

function istApi(anfrage: HttpRequest<unknown>): boolean {
  return /(^|\/)api\//.test(anfrage.url);
}

function anmeldungNoetig(fehler: unknown): boolean {
  return (
    fehler instanceof HttpErrorResponse &&
    fehler.status === 401 &&
    (fehler.error as { code?: string } | null)?.code === 'anmeldung.noetig'
  );
}
