import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { createAppConfig } from './app/app.config';
import { ladeLaufzeitKonfiguration } from './app/core/konfiguration/laufzeit-konfiguration';

// Die Konfiguration (Adresse der API) wird zur Laufzeit geladen, damit derselbe Build
// auf Azure (eigene API-Adresse) und auf IIS (gleiche Adresse) läuft.
ladeLaufzeitKonfiguration()
  .then((konfiguration) => bootstrapApplication(App, createAppConfig(konfiguration)))
  .catch((fehler: unknown) => console.error(fehler));
