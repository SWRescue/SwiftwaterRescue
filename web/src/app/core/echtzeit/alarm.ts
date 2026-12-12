import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { alarmtonSpielen } from './alarmton';
import { EchtzeitService, MeldungDto } from './echtzeit.service';
import { einsatzMerken } from '../../features/einsatz/einsatzwahl';

/**
 * Anzeige eingehender Meldungen, solange die App offen ist (EI-41): Alarm und Test rot mit Ton, Nachrichten und
 * Einsatzende als Hinweis. Bleibt stehen, bis die Person sie schliesst oder den Einsatz öffnet.
 */
@Component({
  selector: 'sw-alarm',
  imports: [TranslocoDirective, RouterLink],
  template: `
    @if (offen(); as m) {
      <div
        *transloco="let t"
        class="alarm"
        [class.hinweis-art]="m.art === 'nachricht' || m.art === 'ende'"
        role="alert"
        data-test="alarm"
      >
        <strong>{{ t('alarm.' + m.art) }}</strong>
        <span translate="no">{{ m.titel }}</span>
        <span translate="no">{{ m.text }}</span>
        <span class="knoepfe">
          @if (m.einsatzId) {
            <a
              [routerLink]="[pfad() ?? '/o/' + mandant() + '/einsaetze', m.einsatzId]"
              (click)="oeffnen(m)"
            >
              {{ t('alarm.oeffnen') }}
            </a>
          }
          <button type="button" (click)="offen.set(null)">{{ t('allgemein.schliessen') }}</button>
        </span>
      </div>
    }
  `,
  styles: `
    .alarm {
      position: fixed;
      inset: 0.5rem 0.5rem auto;
      z-index: 1000;
      display: grid;
      gap: 0.3rem;
      padding: 0.8rem 1rem;
      border-radius: 0.5rem;
      background: var(--alarm);
      color: #fff;
      box-shadow: 0 0.3rem 1rem var(--schatten);
    }
    .alarm.hinweis-art {
      background: var(--ex);
    }
    .alarm a {
      color: #fff;
    }
    /* Die globalen Knöpfe sind hell; im roten Alarm durchsichtig mit weisser Schrift und Rand. */
    .alarm button {
      color: #fff;
      background: transparent;
      border: 1px solid #fff;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Alarm {
  private readonly echtzeit = inject(EchtzeitService);
  readonly mandant = input.required<string>();
  /** Liste der Einsätze, falls nicht unter /o/<mandant> (Demo). */
  readonly pfad = input<string | null>(null);
  protected readonly offen = signal<MeldungDto | null>(null);

  /** EI-35: Das Antippen einer Alarmmeldung zeigt deren Einsatz und merkt ihn als Wahl. */
  protected oeffnen(m: MeldungDto): void {
    einsatzMerken(this.mandant(), m.einsatzId ?? null);
    this.offen.set(null);
  }

  constructor() {
    effect(() => {
      const meldung = this.echtzeit.meldung();
      if (!meldung || meldung.mandant.toLowerCase() !== this.mandant().toLowerCase()) {
        return;
      }
      this.offen.set(meldung);
      if (meldung.art === 'alarm' || meldung.art === 'test') {
        alarmtonSpielen(meldung.stufe);
      } else if (meldung.art === 'nachricht') {
        alarmtonSpielen(meldung.stufe === 'Keine' ? 'Keine' : 'Leise', 0.5);
      }
    });
  }
}
