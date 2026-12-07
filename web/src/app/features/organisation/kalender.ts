import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { kalenderAbfragen } from '../../core/api/generiert/fn/verwaltung/kalender-abfragen';
import { KalenderEintragDto } from '../../core/api/generiert/models/kalender-eintrag-dto';
import { Meldung } from '../../shared/meldung/meldung';
import { Name } from './name';
import { OrganisationKontext } from './organisation-kontext';

const TAG_MS = 86_400_000;

/** Datum als JJJJ-MM-TT in Ortszeit. */
function tagText(d: Date): string {
  const z = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${z(d.getMonth() + 1)}-${z(d.getDate())}`;
}

/**
 * Kalender (EI-40) ohne Verwaltungsrecht: Monatsansicht und Liste der terminlichen Angaben. In Etappe 2
 * Abwesenheiten, regelmässige Einsatzzeiten und ablaufende Ausbildungen; Einsätze und Übungen folgen.
 */
@Component({
  selector: 'sw-kalender',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung, Name],
  template: `
    <section *transloco="let t">
      <div class="knoepfe">
        <h2>{{ t('kalender.titel') }}</h2>
        <button type="button" (click)="blaettern(-1)" [attr.aria-label]="t('kalender.zurueck')">
          ‹
        </button>
        <strong>{{ monat() | date: 'MMMM yyyy' }}</strong>
        <button type="button" (click)="blaettern(1)" [attr.aria-label]="t('kalender.weiter')">
          ›
        </button>
        <button type="button" (click)="heute()">{{ t('kalender.heute') }}</button>
        @if (darfAlle()) {
          <label class="feld zeile">
            <input type="checkbox" [ngModel]="alle()" (ngModelChange)="alle.set($event)" />
            {{ t('kalender.alle_abwesenheiten') }}
          </label>
        }
      </div>
      @if (eintraege.error()) {
        <sw-meldung>{{ t('fehler.allgemein.unerwartet') }}</sw-meldung>
      }
      <div class="monat" role="grid" data-test="kalender">
        @for (tag of wochentage; track tag) {
          <div class="kopf" role="columnheader">{{ t('wochentag.' + tag) }}</div>
        }
        @for (z of zellen(); track z.text) {
          <div class="tag" role="gridcell" [class.fremd]="!z.imMonat" [class.heute]="z.heute">
            <span class="nummer">{{ z.datum.getDate() }}</span>
            @for (e of z.eintraege; track $index) {
              <span class="eintrag" [class]="e.art" [title]="e.text">{{ t(kurz(e)) }}</span>
            }
          </div>
        }
      </div>
      <h3>{{ t('kalender.liste') }}</h3>
      <ul data-test="kalender-liste">
        @for (e of liste(); track $index) {
          <li>
            {{ e.von | date: 'EE dd.MM. HH:mm' }}
            @if (e.bis) {
              – {{ e.bis | date: 'EE dd.MM. HH:mm' }}
            }
            · {{ t(kurz(e)) }}
            @if (e.art === 'ausbildung') {
              <span translate="no">{{ e.text }}</span>
            }
            @if (alle()) {
              · <sw-name [kontoId]="e.kontoId" />
            }
            @if (e.bemerkung) {
              <span class="hinweis" translate="no">· {{ e.bemerkung }}</span>
            }
          </li>
        } @empty {
          <li class="hinweis">{{ t('kalender.leer') }}</li>
        }
      </ul>
    </section>
  `,
  styles: `
    .monat {
      display: grid;
      grid-template-columns: repeat(7, minmax(0, 1fr));
      gap: 2px;
    }
    .kopf {
      font-weight: 600;
      text-align: center;
    }
    .tag {
      min-height: 4.5rem;
      padding: 0.2rem;
      border: 1px solid var(--line);
      border-radius: 4px;
      overflow: hidden;
    }
    .fremd {
      opacity: 0.45;
    }
    .heute {
      border-color: var(--ex);
    }
    .nummer {
      font-size: 0.8rem;
      color: var(--mut);
    }
    .eintrag {
      display: block;
      margin-top: 2px;
      padding: 0 0.2rem;
      border-radius: 3px;
      font-size: 0.75rem;
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
      background: var(--hov);
    }
    .abwesenheit {
      background: color-mix(in srgb, var(--alarm) 25%, transparent);
    }
    .regel {
      background: color-mix(in srgb, var(--ex) 25%, transparent);
    }
    .ausbildung {
      background: color-mix(in srgb, #e0a100 30%, transparent);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Kalender {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly wochentage = [0, 1, 2, 3, 4, 5, 6];
  protected readonly darfAlle = this.kontext.darf('avail');
  protected readonly alle = signal(false);
  protected readonly monat = signal(new Date(new Date().getFullYear(), new Date().getMonth(), 1));

  /** Erster Montag der Monatsansicht. */
  private readonly start = computed(() => {
    const m = this.monat();
    return new Date(m.getFullYear(), m.getMonth(), 1 - ((m.getDay() + 6) % 7));
  });

  protected readonly eintraege = resource({
    params: () => ({ mandant: this.kontext.kennung(), start: this.start(), alle: this.alle() }),
    loader: ({ params }) =>
      this.api.invoke(kalenderAbfragen, {
        mandant: params.mandant,
        von: tagText(params.start),
        bis: tagText(new Date(params.start.getTime() + 41 * TAG_MS)),
        alle: params.alle,
      }),
  });

  protected readonly zellen = computed(() => {
    const heute = tagText(new Date());
    const eintraege = this.eintraege.value() ?? [];
    return Array.from({ length: 42 }, (_, i) => {
      const s = this.start();
      const datum = new Date(s.getFullYear(), s.getMonth(), s.getDate() + i);
      const beginn = datum.getTime();
      const ende = beginn + TAG_MS;
      return {
        datum,
        text: tagText(datum),
        imMonat: datum.getMonth() === this.monat().getMonth(),
        heute: tagText(datum) === heute,
        eintraege: eintraege.filter((e) => {
          const von = new Date(e.von).getTime();
          const bis = e.bis ? new Date(e.bis).getTime() : von + 1;
          return von < ende && bis > beginn;
        }),
      };
    });
  });

  protected readonly liste = computed(() => {
    const m = this.monat();
    const beginn = m.getTime();
    const ende = new Date(m.getFullYear(), m.getMonth() + 1, 1).getTime();
    return (this.eintraege.value() ?? []).filter((e) => {
      const von = new Date(e.von).getTime();
      const bis = e.bis ? new Date(e.bis).getTime() : von + 1;
      return von < ende && bis > beginn;
    });
  });

  protected kurz(e: KalenderEintragDto): string {
    switch (e.art) {
      case 'abwesenheit':
        return 'verfuegbarkeit.' + e.text;
      case 'regel':
        return e.text === 'einsatzzeit'
          ? 'verfuegbarkeit.einsatzzeit'
          : 'verfuegbarkeit.regel_ausgesetzt';
      default:
        return 'kalender.ausbildung_ablauf';
    }
  }

  protected blaettern(richtung: number): void {
    const m = this.monat();
    this.monat.set(new Date(m.getFullYear(), m.getMonth() + richtung, 1));
  }

  protected heute(): void {
    this.monat.set(new Date(new Date().getFullYear(), new Date().getMonth(), 1));
  }
}
