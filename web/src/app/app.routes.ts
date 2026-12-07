import { Routes } from '@angular/router';

// Bereiche werden nachgeladen (ADR 0010): einsatz, verwaltung, kalender, meine-einsaetze, oeffentlich, gast, hilfe
export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./features/start/start').then((m) => m.Start),
  },
  { path: '**', redirectTo: '' },
];
