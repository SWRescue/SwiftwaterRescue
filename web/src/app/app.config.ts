import { provideHttpClient, withFetch } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';
import { provideApiConfiguration } from './core/api/generiert/api-configuration';
import { provideI18n } from './core/i18n/i18n.providers';
import { LaufzeitKonfiguration } from './core/konfiguration/laufzeit-konfiguration';

export function createAppConfig(konfiguration: LaufzeitKonfiguration): ApplicationConfig {
  return {
    providers: [
      provideBrowserGlobalErrorListeners(),
      provideRouter(routes, withComponentInputBinding()),
      provideHttpClient(withFetch()),
      provideApiConfiguration(konfiguration.apiBasis),
      provideI18n(),
    ],
  };
}
