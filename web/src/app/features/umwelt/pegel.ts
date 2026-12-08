import { ChangeDetectionStrategy, Component, inject, input, output } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { EinsatzMessstationenDto } from '../../core/api/generiert/models/einsatz-messstationen-dto';
import { MessstationDto } from '../../core/api/generiert/models/messstation-dto';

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

/**
 * Seitenfenster «Pegel und Abfluss» (PA-01 bis PA-07): nächste Messstationen des BAFU mit aktuellen Werten und die
 * zu Beginn und Ende des Einsatzes festgehaltenen Werte.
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
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Pegel {
  private readonly transloco = inject(TranslocoService);

  readonly daten = input<EinsatzMessstationenDto | null>(null);
  readonly waehlen = output<MessstationDto>();

  protected text(s: Parameters<typeof stationText>[0]): string {
    return stationText(s, (k, p) => this.transloco.translate(k, p));
  }
}
