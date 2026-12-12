import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { createAppConfig } from './app/app.config';
import { ladeLaufzeitKonfiguration } from './app/core/konfiguration/laufzeit-konfiguration';
import { systemSymboleSetzen } from './app/core/pwa/pwa';

// Die Konfiguration (Adresse der API) wird zur Laufzeit geladen, damit derselbe Build
// auf Azure (eigene API-Adresse) und auf IIS (gleiche Adresse) läuft.
ladeLaufzeitKonfiguration()
  .then((konfiguration) => {
    systemSymboleSetzen(konfiguration.system, document);
    return bootstrapApplication(App, createAppConfig(konfiguration));
  })
  .catch((fehler: unknown) => console.error(fehler));
