import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterOutlet } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { Kopf } from './shared/kopf/kopf';
import { VerbindungHinweis } from './shared/verbindung/verbindung-hinweis';
import { VersionHinweis } from './shared/version/version-hinweis';

@Component({
  selector: 'sw-root',
  imports: [RouterOutlet, Kopf, VersionHinweis, VerbindungHinweis],
  template: '<sw-verbindung-hinweis /><sw-kopf /><router-outlet /><sw-version-hinweis />',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  constructor() {
    // <html lang> folgt der gewählten Sprache (Vorlesefunktion, Silbentrennung, Übersetzer des Browsers).
    const dokument = inject(DOCUMENT);
    inject(TranslocoService)
      .langChanges$.pipe(takeUntilDestroyed())
      .subscribe((sprache) => (dokument.documentElement.lang = sprache));
  }
}
