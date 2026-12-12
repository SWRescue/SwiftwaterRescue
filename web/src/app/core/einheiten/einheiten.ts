import { Injectable, computed, inject, resource } from '@angular/core';
import { Api } from '../api/generiert/api';
import { einstellungenAbfragen } from '../api/generiert/fn/verwaltung/einstellungen-abfragen';
import { SitzungService } from '../anmeldung/sitzung.service';
import { OrganisationKontext } from '../../features/organisation/organisation-kontext';

export type Einheit = 'ms' | 'kmh' | 'beide';

export function alsEinheit(w: string | null | undefined): Einheit | null {
  return w === 'ms' || w === 'kmh' || w === 'beide' ? w : null;
}

/**
 * Geschwindigkeit (gespeichert in m/s) als Text in der gewählten Einheit (KO-09), mit Zahlenformat der Sprache.
 * «beide» zeigt m/s und km/h.
 */
export function geschwindigkeitText(
  ms: number | string | null | undefined,
  einheit: Einheit,
  sprache = 'de',
  stellen = 1,
): string {
  if (ms === null || ms === undefined || ms === '' || !Number.isFinite(Number(ms))) {
    return '–';
  }
  const f = new Intl.NumberFormat(sprache === 'de' ? 'de-CH' : sprache, {
    maximumFractionDigits: stellen,
  });
  const v = Number(ms);
  const a = `${f.format(v)} m/s`;
  const b = `${f.format(v * 3.6)} km/h`;
  return einheit === 'ms' ? a : einheit === 'kmh' ? b : `${a} (${b})`;
}

/** Eingabe: Wert in der gewählten Einheit nach m/s (bei «beide» gilt m/s). */
export function nachMs(wert: number, einheit: Einheit): number {
  return einheit === 'kmh' ? wert / 3.6 : wert;
}

/** Wert in m/s für ein Eingabefeld in der gewählten Einheit. */
export function vonMs(ms: number, einheit: Einheit): number {
  return einheit === 'kmh' ? ms * 3.6 : ms;
}

/** Wirksame Einheit der Geschwindigkeiten: Wahl im Profil, sonst Vorgabe der Organisation, sonst km/h (KO-09). */
@Injectable({ providedIn: 'root' })
export class Einheiten {
  private readonly api = inject(Api);
  private readonly sitzung = inject(SitzungService);
  private readonly kontext = inject(OrganisationKontext);
  private readonly vorgabe = resource({
    params: () =>
      alsEinheit(this.sitzung.ich()?.geschwindigkeit)
        ? undefined
        : this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(einstellungenAbfragen, { mandant }),
  });
  readonly einheit = computed<Einheit>(
    () =>
      alsEinheit(this.sitzung.ich()?.geschwindigkeit) ??
      alsEinheit(this.vorgabe.hasValue() ? this.vorgabe.value().geschwindigkeit : null) ??
      'kmh',
  );
  /** Eingabe in km/h nur bei «kmh»; sonst m/s. */
  readonly eingabeKmh = computed(() => this.einheit() === 'kmh');
}
