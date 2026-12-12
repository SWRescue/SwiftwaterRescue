import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { EinsatzMessstationenDto } from '../../core/api/generiert/models/einsatz-messstationen-dto';
import { MessstationDto } from '../../core/api/generiert/models/messstation-dto';
import { PegelwarnungDto } from '../../core/api/generiert/models/pegelwarnung-dto';
import { SchwallbetriebDto } from '../../core/api/generiert/models/schwallbetrieb-dto';

type Uebersetzen = (k: string, p?: Record<string, unknown>) => string;

/** Messwerte einer Station als kurzer Text: Abfluss, Pegel, Temperatur, Gefahrenstufe. */
export function stationText(
  s: Pick<
    MessstationDto,
    'abfluss' | 'pegel' | 'pegelMeereshoehe' | 'temperatur' | 'gefahrenstufe'
  >,
  t: Uebersetzen,
): string {
  const z = (v: number | string | null | undefined, stellen: number) =>
    v === null || v === undefined || v === '' ? null : Number(v).toFixed(stellen);
  const teile = [
    z(s.abfluss, 1) && t('umwelt.abfluss', { wert: z(s.abfluss, 1) }),
    z(s.pegelMeereshoehe, 2) && t('umwelt.pegel_mum', { wert: z(s.pegelMeereshoehe, 2) }),
    !s.pegelMeereshoehe && z(s.pegel, 2) && t('umwelt.pegel_m', { wert: z(s.pegel, 2) }),
    z(s.temperatur, 1) && t('umwelt.temperatur', { wert: z(s.temperatur, 1) }),
    s.gefahrenstufe ? t('umwelt.gefahrenstufe', { stufe: s.gefahrenstufe }) : null,
  ].filter(Boolean);
  return teile.length ? teile.join(' · ') : t('umwelt.keine_werte');
}

/** Text einer Pegelwarnung (PA-18): Werte und Zeitraum, ohne Empfehlung zur Fliessgeschwindigkeit. */
export function warnungText(
  w: Pick<PegelwarnungDto, 'art' | 'von' | 'bis' | 'seit' | 'zeit'>,
  t: Uebersetzen,
): string {
  const von = Number(w.von);
  const bis = Number(w.bis);
  const minuten = Math.max(0, Math.round((Date.parse(w.zeit) - Date.parse(w.seit)) / 60000));
  if (w.art === 'gefahrenstufe') {
    return t('umwelt.warnung.gefahrenstufe', { von, bis });
  }
  if (w.art === 'pegel') {
    return t('umwelt.warnung.pegel', { cm: Math.round((bis - von) * 100), minuten });
  }
  return t('umwelt.warnung.abfluss', {
    von: von.toFixed(1),
    bis: bis.toFixed(1),
    prozent: von > 0 ? Math.round(((bis - von) / von) * 100) : 0,
    minuten,
  });
}

/** Warnungen der letzten Stunde (Hinweis auf der Karte). */
export function neueWarnungen<T extends Pick<PegelwarnungDto, 'zeit'>>(
  warnungen: T[] | null | undefined,
  jetzt = Date.now(),
): T[] {
  return (warnungen ?? []).filter((w) => jetzt - Date.parse(w.zeit) < 3600000);
}

/**
 * Seitenfenster «Pegel und Abfluss» (PA-01 bis PA-07): nächste Messstationen des BAFU mit aktuellen Werten und die
 * zu Beginn und Ende des Einsatzes festgehaltenen Werte; Warnungen bei steigendem Pegel oder Abfluss und
 * Schwallbetriebe im Umkreis (PA-18, PA-20).
 */
@Component({
  selector: 'sw-pegel',
  imports: [TranslocoDirective, DatePipe, DecimalPipe],
  template: `
    <ng-container *transloco="let t">
      @if (daten(); as d) {
        @if (!d.erreichbar) {
          <p class="hinweis">{{ t('umwelt.nicht_erreichbar') }}</p>
        }
        @if (d.ueberwachung; as u) {
          @if (u.warnungen.length) {
            <h3>{{ t('umwelt.warnungen') }}</h3>
            <ul class="liste warnungen" data-test="pegel-warnungen">
              @for (w of u.warnungen; track $index) {
                <li data-test="pegel-warnung">
                  <span>
                    <b translate="no">{{ w.name }}</b>
                    @if (w.flussaufwaerts) {
                      <small> · {{ t('umwelt.flussaufwaerts') }}</small>
                    }
                  </span>
                  <span>{{ warnung(w) }}</span>
                  <small>{{ w.zeit | date: 'short' }}</small>
                </li>
              }
            </ul>
            <p class="hinweis">{{ t('umwelt.warnung_hinweis') }}</p>
          }
          @if (u.schwallbetriebe.length) {
            <h3>🌊 {{ t('umwelt.schwall') }}</h3>
            <p class="hinweis">{{ t('umwelt.schwall_hinweis') }}</p>
            <ul class="liste" data-test="schwallbetriebe">
              @for (s of u.schwallbetriebe; track s.id) {
                <li>
                  <button class="link" (click)="ortZeigen.emit(s)">
                    <b translate="no">{{ s.name }}</b>
                    <small>{{ +s.distanzM / 1000 | number: '1.1-1' }} km</small>
                  </button>
                </li>
              }
            </ul>
          }
          @if (!u.an) {
            <p class="hinweis" data-test="pegel-warnung-aus">{{ t('umwelt.warnung_aus') }}</p>
          } @else if (u.stationen.length) {
            <p class="hinweis" data-test="pegel-ueberwacht">
              {{ t('umwelt.ueberwacht', { anzahl: u.stationen.length }) }}
            </p>
          }
        }
        @if (!d.stationen.length) {
          <p>{{ t('umwelt.keine_stationen') }}</p>
        }
        <ul class="liste">
          @for (s of d.stationen; track s.id) {
            <li data-test="station">
              <button class="link" (click)="waehlen.emit(s)">
                <b translate="no">{{ s.gewaesser }}, {{ s.name }}</b>
                @if (s.distanzM !== null && s.distanzM !== undefined) {
                  <small>{{ +s.distanzM / 1000 | number: '1.1-1' }} km</small>
                }
              </button>
              <span>{{ text(s) }}</span>
              @if (s.einordnung) {
                <small translate="no">{{ s.einordnung }}</small>
              }
            </li>
          }
        </ul>
        @if (d.protokoll.length) {
          <h3>{{ t('umwelt.protokoll') }}</h3>
          <ul class="liste">
            @for (m of d.protokoll; track $index) {
              <li>
                <small>{{ t('umwelt.phase.' + m.phase) }} · {{ m.zeit | date: 'short' }}</small>
                <span translate="no">{{ m.name }}</span>
                <span>{{ text(m) }}</span>
              </li>
            }
          </ul>
        }
        @if (d.abgerufen) {
          <p class="hinweis">
            {{ t('umwelt.abgerufen', { zeit: (d.abgerufen | date: 'shortTime') }) }}
          </p>
        }
        <p class="hinweis">{{ t('umwelt.quelle') }}</p>
      } @else {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </ng-container>
  `,
  styles: `
    .liste {
      list-style: none;
      padding: 0;
      display: grid;
      gap: 0.5rem;
    }
    .liste li {
      display: grid;
      gap: 0.1rem;
    }
    .link {
      all: unset;
      cursor: pointer;
      display: flex;
      gap: 0.4rem;
      align-items: baseline;
    }
    .hinweis {
      font-size: 0.85rem;
      opacity: 0.8;
    }
    h3 {
      margin: 0.4rem 0 0;
    }
    .warnungen li {
      border-left: 4px solid #0284c7;
      padding-left: 0.5rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Pegel {
  private readonly transloco = inject(TranslocoService);

  readonly daten = input<EinsatzMessstationenDto | null>(null);
  readonly waehlen = output<MessstationDto>();
  readonly ortZeigen = output<SchwallbetriebDto>();

  protected text(s: Parameters<typeof stationText>[0]): string {
    return stationText(s, (k, p) => this.transloco.translate(k, p));
  }

  protected warnung(w: PegelwarnungDto): string {
    return warnungText(w, (k, p) => this.transloco.translate(k, p));
  }
}
