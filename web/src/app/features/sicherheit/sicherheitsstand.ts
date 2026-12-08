import { DestroyRef, Injectable, inject, resource, signal } from '@angular/core';
import { Api } from '../../core/api/generiert/api';
import { sicherheitsstandAbfragen } from '../../core/api/generiert/fn/sicherheit/sicherheitsstand-abfragen';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Abfrageintervall des Sicherheitsstands; der Server prüft dabei Warnungen und Totmann. */
export const SICHERHEIT_INTERVALL_MS = 10_000;

/**
 * Stand von Notruf, Wasserzeit und Totmann eines Einsatzes für Leiste und Seitenfenster der Karte; wird regelmässig
 * neu geladen, solange die Seite sichtbar ist.
 */
@Injectable()
export class Sicherheitsstand {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);

  /** Einsatz; leer = keine Abfrage. */
  readonly einsatzId = signal<string | null>(null);

  readonly stand = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      const id = this.einsatzId();
      return mandant && id ? { mandant, id } : undefined;
    },
    loader: ({ params }) => this.api.invoke(sicherheitsstandAbfragen, params),
  });

  readonly mandant = this.kontext.kennung;

  constructor() {
    const zeitgeber = setInterval(() => {
      if (document.visibilityState === 'visible' && this.einsatzId()) {
        this.stand.reload();
      }
    }, SICHERHEIT_INTERVALL_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(zeitgeber));
  }

  /** Eigener Standort für den Notruf; ohne Freigabe oder nach 5 s leer. */
  static standort(): Promise<{ breite: number; laenge: number } | null> {
    return new Promise((fertig) => {
      if (!('geolocation' in navigator)) {
        fertig(null);
        return;
      }
      navigator.geolocation.getCurrentPosition(
        (p) => fertig({ breite: p.coords.latitude, laenge: p.coords.longitude }),
        () => fertig(null),
        { enableHighAccuracy: true, timeout: 5000, maximumAge: 30_000 },
      );
    });
  }
}

/** Dauer in Minuten und Sekunden (mm:ss bzw. h:mm:ss). */
export function uhr(sekunden: number): string {
  const s = Math.max(0, Math.floor(sekunden));
  const h = Math.floor(s / 3600);
  const m = Math.floor((s % 3600) / 60);
  const r = String(s % 60).padStart(2, '0');
  return h ? `${h}:${String(m).padStart(2, '0')}:${r}` : `${m}:${r}`;
}
