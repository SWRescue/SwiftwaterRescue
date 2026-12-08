import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ApiConfiguration } from '../../core/api/generiert/api-configuration';
import { EintragDto } from '../../core/api/generiert/models/eintrag-dto';
import { VorschlagDto } from '../../core/api/generiert/models/vorschlag-dto';

/**
 * Hoch- und Herunterladen von Dateien der Ablage. Dateien gehen als Rohdaten an die API (das generierte
 * `Api.invoke` kennt nur Text-Bodies); der Token kommt über den Interceptor, darum laden wir Dateien als Blob
 * und öffnen sie über eine Objekt-Adresse.
 */
@Injectable({ providedIn: 'root' })
export class Dateien {
  private readonly http = inject(HttpClient);
  private readonly konfiguration = inject(ApiConfiguration);

  /** Neue Datei im Ordner (DO-01). */
  hochladen(mandant: string, ordnerId: string, datei: File): Promise<EintragDto> {
    return this.senden<EintragDto>(
      mandant,
      `dokumente/ordner/${ordnerId}/dateien?name=${encodeURIComponent(datei.name)}`,
      datei,
    );
  }

  /** Neue Version einer Datei (DO-02). */
  version(mandant: string, id: string, datei: File, wesentlich: boolean): Promise<EintragDto> {
    return this.senden<EintragDto>(
      mandant,
      `dokumente/eintraege/${id}/versionen?name=${encodeURIComponent(datei.name)}&wesentlich=${wesentlich}`,
      datei,
    );
  }

  /** Datei zum eigenen Vorschlag (DO-10). */
  vorschlag(mandant: string, id: string, datei: File): Promise<VorschlagDto> {
    return this.senden<VorschlagDto>(
      mandant,
      `dokumente/vorschlaege/${id}/datei?name=${encodeURIComponent(datei.name)}`,
      datei,
    );
  }

  /** Lädt eine Datei als Blob; Pfad unter /api/t/{mandant}. */
  laden(mandant: string, pfad: string): Promise<Blob> {
    return firstValueFrom(this.http.get(this.url(mandant, pfad), { responseType: 'blob' }));
  }

  /** Öffnet die Datei in einem neuen Fenster (anzeigbare Typen) oder lädt sie herunter. */
  async oeffnen(mandant: string, pfad: string, name: string, anzeigen: boolean): Promise<void> {
    const blob = await this.laden(mandant, pfad);
    speichern(blob, name, anzeigen);
  }

  private senden<T>(mandant: string, pfad: string, datei: File): Promise<T> {
    return firstValueFrom(
      this.http.post<T>(this.url(mandant, pfad), datei, {
        headers: new HttpHeaders({ 'Content-Type': 'application/octet-stream' }),
      }),
    );
  }

  private url(mandant: string, pfad: string): string {
    return `${this.konfiguration.rootUrl}/api/t/${encodeURIComponent(mandant)}/${pfad}`;
  }
}

/** Zeigt einen Blob an oder lädt ihn herunter; die Objekt-Adresse wird danach freigegeben. */
export function speichern(blob: Blob, name: string, anzeigen: boolean): void {
  const adresse = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = adresse;
  a.rel = 'noopener';
  if (anzeigen) {
    a.target = '_blank';
  } else {
    a.download = name;
  }
  a.click();
  setTimeout(() => URL.revokeObjectURL(adresse), 60_000);
}

/** Lesbare Grösse («1.2 MB»). */
export function groesse(bytes: number | string | null | undefined): string {
  const b = Number(bytes ?? 0);
  if (b < 1024) return `${b} B`;
  if (b < 1024 * 1024) return `${(b / 1024).toFixed(0)} kB`;
  return `${(b / 1024 / 1024).toFixed(1)} MB`;
}

/** Nur http(s)-Links (DO-01). */
export function sichererLink(url: string | null | undefined): string | null {
  return url && /^https?:\/\//i.test(url) ? url : null;
}

/** Ordner mit Tiefe, in Baumreihenfolge. */
export function baum<
  T extends { id: string; elternId?: string | null; reihenfolge: number | string; name: string },
>(ordner: readonly T[]): { o: T; tiefe: number }[] {
  const kinder = new Map<string | null, T[]>();
  for (const o of ordner) {
    const k = o.elternId ?? null;
    kinder.set(k, [...(kinder.get(k) ?? []), o]);
  }
  const aus: { o: T; tiefe: number }[] = [];
  const besucht = new Set<string>();
  const gehen = (eltern: string | null, tiefe: number) => {
    for (const o of [...(kinder.get(eltern) ?? [])].sort(
      (a, b) => Number(a.reihenfolge) - Number(b.reihenfolge) || a.name.localeCompare(b.name),
    )) {
      if (besucht.has(o.id)) continue;
      besucht.add(o.id);
      aus.push({ o, tiefe });
      gehen(o.id, tiefe + 1);
    }
  };
  gehen(null, 0);
  // Ordner ohne sichtbare Eltern (Leserecht nur weiter unten) oben anhängen
  for (const o of ordner) {
    if (!besucht.has(o.id)) {
      besucht.add(o.id);
      aus.push({ o, tiefe: 0 });
      gehen(o.id, 1);
    }
  }
  return aus;
}
