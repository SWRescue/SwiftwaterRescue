import { HttpErrorResponse } from '@angular/common/http';

/**
 * Fehlercode einer API-Antwort (ProblemDetails `code`, z. B. «passwort.zu_kurz») als Übersetzungsschlüssel
 * unter «fehler.». Unbekanntes wird zu «allgemein.unerwartet», ein fehlender Server zu «allgemein.offline».
 */
export function fehlerSchluessel(fehler: unknown): string {
  // resource() verpackt Fehler, die keine Error sind, in einen Error mit `cause`.
  if (!(fehler instanceof HttpErrorResponse) && fehler instanceof Error && fehler.cause) {
    return fehlerSchluessel(fehler.cause);
  }
  if (fehler instanceof HttpErrorResponse) {
    if (fehler.status === 0) {
      return 'fehler.allgemein.offline';
    }
    const code = (fehler.error as { code?: unknown } | null)?.code;
    if (typeof code === 'string' && /^[a-z_]+\.[a-z_]+$/.test(code)) {
      return `fehler.${code}`;
    }
  }
  return 'fehler.allgemein.unerwartet';
}
