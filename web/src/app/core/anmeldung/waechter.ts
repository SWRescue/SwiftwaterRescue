import { inject } from '@angular/core';
import { toObservable } from '@angular/core/rxjs-interop';
import { CanMatchFn, Router } from '@angular/router';
import { filter, firstValueFrom } from 'rxjs';
import { SitzungService } from './sitzung.service';

async function bereit(sitzung: SitzungService): Promise<void> {
  if (!sitzung.bereit()) {
    await firstValueFrom(toObservable(sitzung.bereit).pipe(filter(Boolean)));
  }
}

/** Nur angemeldet; ist ein Passwortwechsel fällig, zuerst dorthin. */
export const angemeldet: CanMatchFn = async (_route, segmente) => {
  const sitzung = inject(SitzungService);
  const router = inject(Router);
  await bereit(sitzung);
  const ich = sitzung.ich();
  const ziel = '/' + segmente.map((s) => s.path).join('/');
  if (!ich) {
    return router.createUrlTree(['/anmelden'], { queryParams: { ziel } });
  }
  if (ich.passwortWechselNoetig && ziel !== '/konto') {
    return router.createUrlTree(['/konto'], { fragment: 'passwort' });
  }
  return true;
};

/** Nur für die Plattform-Administration. */
export const plattformAdministration: CanMatchFn = async () => {
  const sitzung = inject(SitzungService);
  await bereit(sitzung);
  return sitzung.ich()?.istPlattformAdministrator === true || inject(Router).createUrlTree(['/']);
};

/** Anmeldeseiten: wer schon angemeldet ist, kommt auf die Startseite. */
export const abgemeldet: CanMatchFn = async () => {
  const sitzung = inject(SitzungService);
  await bereit(sitzung);
  return !sitzung.angemeldet() || inject(Router).createUrlTree(['/']);
};
