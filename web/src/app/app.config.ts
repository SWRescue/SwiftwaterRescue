import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  isDevMode,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { SitzungService } from './core/anmeldung/sitzung.service';
import { demoInterceptor } from './core/demo/demo-modus';
import { tokenInterceptor } from './core/anmeldung/token.interceptor';
import { provideApiConfiguration } from './core/api/generiert/api-configuration';
import { provideGebietsschema } from './core/i18n/gebietsschema';
import { provideI18n } from './core/i18n/i18n.providers';
import { LaufzeitKonfiguration } from './core/konfiguration/laufzeit-konfiguration';
import { Pwa, offlineInterceptor } from './core/pwa/pwa';

export function createAppConfig(konfiguration: LaufzeitKonfiguration): ApplicationConfig {
  return {
    providers: [
      provideBrowserGlobalErrorListeners(),
      provideRouter(routes, withComponentInputBinding()),
      provideHttpClient(
        withFetch(),
        withInterceptors([demoInterceptor, tokenInterceptor, offlineInterceptor]),
      ),
      provideApiConfiguration(konfiguration.apiBasis),
      provideI18n(),
      provideGebietsschema(),
      // Gespeicherte Sitzung im Hintergrund aufnehmen; die Wächter warten darauf.
      provideAppInitializer(() => {
        void inject(SitzungService).starten();
      }),
      // Service Worker nur im fertigen Build (ng serve lädt sonst Dateien aus dem Zwischenspeicher).
      provideAppInitializer(() => {
        if (!isDevMode()) {
          void inject(Pwa).starten();
        }
      }),
    ],
  };
}
