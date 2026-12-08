import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { fotoAendern } from '../../core/api/generiert/fn/dokumente/foto-aendern';
import { fotoLoeschen } from '../../core/api/generiert/fn/dokumente/foto-loeschen';
import { fotoSenden } from '../../core/api/generiert/fn/dokumente/foto-senden';
import { FotoDto } from '../../core/api/generiert/models/foto-dto';
import { FotosDto } from '../../core/api/generiert/models/fotos-dto';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Dateien, groesse, speichern } from './dateien';

/** Kante der Vorschau in Pixeln. */
const VORSCHAU_KANTE = 320;

/** Neue Grösse, damit die längere Kante höchstens `kante` misst; nie vergrössern. */
export function masse(breite: number, hoehe: number, kante: number): { b: number; h: number } {
  const f = Math.min(1, kante / Math.max(breite, hoehe, 1));
  return { b: Math.max(1, Math.round(breite * f)), h: Math.max(1, Math.round(hoehe * f)) };
}

/** Base64 ohne Präfix aus einer Data-URL. */
export function base64(dataUrl: string): string {
  const i = dataUrl.indexOf(',');
  return i < 0 ? dataUrl : dataUrl.slice(i + 1);
}

/**
 * Verkleinert ein Bild auf dem Gerät und speichert es neu als JPEG (FO-02). Das Neuzeichnen entfernt EXIF-Daten
 * (auch den Aufnahmeort) und übernimmt die Drehung des Bilds.
 */
async function verkleinern(datei: Blob, kante: number, qualitaet: number): Promise<string> {
  const bild = await createImageBitmap(datei, { imageOrientation: 'from-image' });
  try {
    const { b, h } = masse(bild.width, bild.height, kante);
    const leinwand = document.createElement('canvas');
    leinwand.width = b;
    leinwand.height = h;
    const ctx = leinwand.getContext('2d');
    if (!ctx) throw new Error('canvas');
    ctx.drawImage(bild, 0, 0, b, h);
    return base64(leinwand.toDataURL('image/jpeg', Math.min(1, Math.max(0.3, qualitaet / 100))));
  } finally {
    bild.close();
  }
}

/** Aktueller Standort oder null (nach höchstens 10 s). */
function standort(): Promise<GeolocationPosition | null> {
  return new Promise((fertig) => {
    if (!navigator.geolocation) {
      fertig(null);
      return;
    }
    navigator.geolocation.getCurrentPosition(fertig, () => fertig(null), {
      enableHighAccuracy: true,
      timeout: 10_000,
      maximumAge: 30_000,
    });
  });
}

/**
 * Fotos im Einsatz (FO-01 bis FO-05): mit Teilnahme oder Leitung aufnehmen bzw. wählen, auf dem Gerät verkleinern und
 * mit Standort senden; Liste mit Vorschau, Bemerkung ändern und löschen (eigene, Leitung alle).
 */
@Component({
  selector: 'sw-fotos',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung],
  template: `
    <div *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (senden()) {
        <label class="feld">
          {{ t('fotos.bemerkung') }}
          <input name="bemerkung" maxlength="500" [(ngModel)]="bemerkung" />
        </label>
        <label class="zeile">
          <input name="mitort" type="checkbox" [(ngModel)]="mitStandort" />
          {{ t('fotos.mit_standort') }}
        </label>
        <label class="knopf primaer" [class.gesperrt]="aktion.laeuft()">
          📷 {{ t(aktion.laeuft() ? 'fotos.sendet' : 'fotos.aufnehmen') }}
          <input
            type="file"
            accept="image/*"
            capture="environment"
            class="unsichtbar"
            data-test="foto-datei"
            [disabled]="aktion.laeuft()"
            (change)="aufnehmen($event)"
          />
        </label>
      }
      @if (daten(); as d) {
        <p class="hinweis">
          {{ t('fotos.belegt', { mb: gr(d.belegtBytes), max: d.einstellungen.speicherMb }) }}
        </p>
        <ul class="fotos" data-test="fotos">
          @for (f of d.fotos; track f.id) {
            <li [class.gewaehlt]="f.id === gewaehlt()">
              @if (vorschau()[f.id]; as url) {
                <button type="button" class="bild" (click)="gross(f)">
                  <img [src]="url" [alt]="t('fotos.foto')" loading="lazy" />
                </button>
              } @else {
                <div class="bild leer">📷</div>
              }
              <div>
                <small>
                  {{ f.aufnahme | date: 'short' }} · <span translate="no">{{ f.person }}</span>
                  @if (f.breite !== null) {
                    · <button type="button" class="link" (click)="zeigen.emit(f)">📍</button>
                  }
                </small>
                @if (bearbeitet() === f.id) {
                  <input
                    name="b"
                    maxlength="500"
                    [(ngModel)]="neueBemerkung"
                    (keydown.enter)="bemerkungSpeichern(f)"
                  />
                  <button type="button" (click)="bemerkungSpeichern(f)">
                    {{ t('allgemein.speichern') }}
                  </button>
                } @else if (f.bemerkung) {
                  <div translate="no">{{ f.bemerkung }}</div>
                }
                @if (f.aendern) {
                  <div class="knoepfe">
                    <button type="button" (click)="bearbeiten(f)">
                      {{ t('allgemein.bearbeiten') }}
                    </button>
                    <button type="button" class="gefahr" (click)="loeschen(f)">
                      {{
                        t(
                          nachfrage() === f.id
                            ? 'allgemein.wirklich_loeschen'
                            : 'allgemein.loeschen'
                        )
                      }}
                    </button>
                  </div>
                }
              </div>
            </li>
          } @empty {
            <li class="hinweis">{{ t('fotos.keine') }}</li>
          }
        </ul>
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </div>
  `,
  styles: `
    .fotos {
      list-style: none;
      padding: 0;
    }
    .fotos li {
      display: flex;
      gap: 0.5rem;
      padding: 0.3rem 0;
      border-bottom: 1px solid rgba(0, 0, 0, 0.08);
    }
    .fotos li.gewaehlt {
      background: var(--panel);
    }
    .bild {
      width: 6rem;
      height: 4.5rem;
      flex: none;
      padding: 0;
      border: none;
      background: rgba(0, 0, 0, 0.06);
      display: grid;
      place-items: center;
    }
    .bild img {
      max-width: 100%;
      max-height: 100%;
    }
    .knopf {
      display: inline-block;
      padding: 0.4rem 0.8rem;
      border-radius: 0.3rem;
      cursor: pointer;
      margin: 0.3rem 0;
    }
    .gesperrt {
      opacity: 0.6;
      pointer-events: none;
    }
    .link {
      background: none;
      border: none;
      padding: 0;
      cursor: pointer;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Fotos {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly dateien = inject(Dateien);
  readonly einsatzId = input.required<string>();
  readonly daten = input<FotosDto | null>(null);
  readonly senden = input(false);
  readonly gewaehlt = input<string | null>(null);
  readonly geaendert = output();
  readonly zeigen = output<FotoDto>();
  protected readonly aktion = new Aktion();
  protected readonly gr = groesse;
  protected readonly vorschau = signal<Record<string, string>>({});
  protected readonly bearbeitet = signal<string | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  protected bemerkung = '';
  protected mitStandort = true;
  protected neueBemerkung = '';
  private readonly laedt = new Set<string>();

  constructor() {
    // Vorschaubilder brauchen die Anmeldung: als Blob laden und als Objekt-Adresse zeigen
    effect(() => {
      for (const f of this.daten()?.fotos ?? []) {
        if (!this.laedt.has(f.id)) {
          this.laedt.add(f.id);
          void this.vorschauLaden(f.id);
        }
      }
    });
    inject(DestroyRef).onDestroy(() => {
      for (const url of Object.values(this.vorschau())) URL.revokeObjectURL(url);
    });
  }

  private pfad(id: string, vorschau: boolean): string {
    return `einsaetze/${this.einsatzId()}/fotos/${id}/bild${vorschau ? '?vorschau=true' : ''}`;
  }

  private async vorschauLaden(id: string): Promise<void> {
    try {
      const blob = await this.dateien.laden(this.kontext.kennung(), this.pfad(id, true));
      this.vorschau.update((v) => ({ ...v, [id]: URL.createObjectURL(blob) }));
    } catch {
      this.laedt.delete(id);
    }
  }

  protected async gross(f: FotoDto): Promise<void> {
    await this.aktion.ausfuehren(null, async () =>
      speichern(
        await this.dateien.laden(this.kontext.kennung(), this.pfad(f.id, false)),
        `foto-${f.aufnahme.slice(0, 19).replace(/[^0-9]/g, '')}.jpg`,
        true,
      ),
    );
  }

  protected async aufnehmen(ereignis: Event): Promise<void> {
    const eingabe = ereignis.target as HTMLInputElement;
    const datei = eingabe.files?.[0];
    eingabe.value = '';
    const d = this.daten();
    if (!datei || !d) return;
    const aufnahme = new Date().toISOString();
    if (
      await this.aktion.ausfuehren('fotos.gesendet', async () => {
        const [bild, klein, pos] = await Promise.all([
          verkleinern(datei, Number(d.einstellungen.kante), Number(d.einstellungen.qualitaet)),
          verkleinern(datei, VORSCHAU_KANTE, 70),
          this.mitStandort ? standort() : Promise.resolve(null),
        ]);
        const c = pos?.coords;
        await this.api.invoke(fotoSenden, {
          mandant: this.kontext.kennung(),
          einsatzId: this.einsatzId(),
          body: {
            bild,
            vorschau: klein,
            aufnahme,
            breite: c?.latitude ?? null,
            laenge: c?.longitude ?? null,
            genauigkeit: c ? Math.round(c.accuracy) : null,
            richtung: c?.heading != null && !Number.isNaN(c.heading) ? Math.round(c.heading) : null,
            bemerkung: leer(this.bemerkung),
          },
        });
      })
    ) {
      this.bemerkung = '';
      this.geaendert.emit();
    }
  }

  protected bearbeiten(f: FotoDto): void {
    this.neueBemerkung = f.bemerkung ?? '';
    this.bearbeitet.set(f.id);
  }

  protected async bemerkungSpeichern(f: FotoDto): Promise<void> {
    if (
      await this.aktion.ausfuehren(null, () =>
        this.api.invoke(fotoAendern, {
          mandant: this.kontext.kennung(),
          einsatzId: this.einsatzId(),
          id: f.id,
          body: { bemerkung: leer(this.neueBemerkung) },
        }),
      )
    ) {
      this.bearbeitet.set(null);
      this.geaendert.emit();
    }
  }

  protected async loeschen(f: FotoDto): Promise<void> {
    if (this.nachfrage() !== f.id) {
      this.nachfrage.set(f.id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('fotos.geloescht', () =>
        this.api.invoke(fotoLoeschen, {
          mandant: this.kontext.kennung(),
          einsatzId: this.einsatzId(),
          id: f.id,
        }),
      )
    ) {
      this.geaendert.emit();
    }
  }
}
