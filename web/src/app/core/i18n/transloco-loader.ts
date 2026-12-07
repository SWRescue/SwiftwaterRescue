import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Translation, TranslocoLoader } from '@jsverse/transloco';

/** Lädt die Wörterbücher aus `public/i18n/<sprache>.json`. */
@Injectable({ providedIn: 'root' })
export class TranslocoHttpLoader implements TranslocoLoader {
  private readonly http = inject(HttpClient);

  getTranslation(sprache: string) {
    return this.http.get<Translation>(`i18n/${sprache}.json`);
  }
}
