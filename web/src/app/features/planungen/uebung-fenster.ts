import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { uebungselementFreigeben } from '../../core/api/generiert/fn/planungen/uebungselement-freigeben';
import { UebungselementDto } from '../../core/api/generiert/models/uebungselement-dto';
import { UebungsstandDto } from '../../core/api/generiert/models/uebungsstand-dto';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { ARTEN, elementTitel } from './uebungselemente';

/**
 * Seitenfenster «Übung» in der Lagekarte, nur für die Übungsleitung (UE-02, UE-03): alle Elemente mit Stand,
 * Freigabe von Hand; ohne vorbereiteten PLS-Zeitpunkt gibt die Übungsleitung Minuten oder eine Uhrzeit an.
 */
@Component({
  selector: 'sw-uebung-fenster',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung],
  template: `
    <div *transloco="let t" class="uebung">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      <p class="hinweis">
        <b translate="no">{{ stand().titel }}</b> ·
        {{ t('uebung.start', { zeit: (stand().start | date: 'HH:mm') }) }}
      </p>
      <ul class="elemente" data-test="uebung-elemente">
        @for (e of stand().elemente; track e.id) {
          <li [class.frei]="!!e.freigegeben">
            <span class="kopf">
              <span class="art" [style.background]="farbe(e)">{{ symbol(e) }}</span>
              <span translate="no">{{ titel(e, t) }}</span>
            </span>
            <small class="hinweis">
              @if (e.freigegeben) {
                {{ t('uebung.freigegeben', { zeit: (e.freigegeben | date: 'HH:mm') }) }}
              } @else if (e.daten.automatisch !== null) {
                {{ t('uebung.automatisch', { n: e.daten.automatisch }) }}
              } @else {
                {{ t('uebung.von_hand') }}
              }
              @if (e.daten.meldung) {
                · <span translate="no">«{{ e.daten.meldung }}»</span>
              }
            </small>
            @if (!e.freigegeben) {
              @if (
                e.daten.vorlauf === null && e.daten.art !== 'extern' && e.daten.art !== 'extern_weg'
              ) {
                <label class="feld zeile">
                  {{ t('uebung.pls_vor') }}
                  <input
                    type="number"
                    min="0"
                    max="1440"
                    [name]="'vor' + e.id"
                    [ngModel]="minuten()[e.id] ?? null"
                    (ngModelChange)="minutenSetzen(e.id, $event)"
                  />
                </label>
              }
              <button
                class="haupt"
                [attr.data-test]="'freigeben-' + e.daten.art"
                [disabled]="aktion.laeuft()"
                (click)="freigeben(e)"
              >
                {{ t('uebung.freigeben') }}
              </button>
            }
          </li>
        } @empty {
          <li class="hinweis">{{ t('uebung.keine') }}</li>
        }
      </ul>
    </div>
  `,
  styles: `
    .elemente {
      list-style: none;
      padding: 0;
      display: grid;
      gap: 0.5rem;
    }
    li {
      display: grid;
      gap: 0.25rem;
      border-bottom: 1px solid var(--rand, #ddd);
      padding-bottom: 0.5rem;
    }
    li.frei {
      opacity: 0.55;
    }
    .kopf {
      display: flex;
      gap: 0.5rem;
      align-items: center;
    }
    .art {
      color: #fff;
      border-radius: 50%;
      width: 1.6rem;
      height: 1.6rem;
      display: inline-grid;
      place-items: center;
      font-size: 0.8rem;
    }
    input {
      width: 5rem;
      font-size: 16px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UebungFenster {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  readonly einsatzId = input.required<string>();
  readonly stand = input.required<UebungsstandDto>();
  readonly geaendert = output();
  protected readonly minuten = signal<Record<string, number | null>>({});

  protected symbol(e: UebungselementDto): string {
    return ARTEN[e.daten.art as keyof typeof ARTEN]?.symbol ?? '?';
  }

  protected farbe(e: UebungselementDto): string {
    return ARTEN[e.daten.art as keyof typeof ARTEN]?.farbe ?? '#666';
  }

  protected titel(e: UebungselementDto, t: (k: string) => string): string {
    return elementTitel(e, this.stand().elemente, t);
  }

  protected minutenSetzen(id: string, wert: number | null): void {
    this.minuten.set({ ...this.minuten(), [id]: wert });
  }

  protected async freigeben(e: UebungselementDto): Promise<void> {
    const mandant = this.kontext.kennung();
    if (!mandant) {
      return;
    }
    const vor = this.minuten()[e.id];
    const ok = await this.aktion.ausfuehren('uebung.freigegeben_ok', () =>
      this.api.invoke(uebungselementFreigeben, {
        mandant,
        einsatzId: this.einsatzId(),
        elementId: e.id,
        body: { minutenVorher: vor ?? null, zeit: null },
      }),
    );
    if (ok) {
      this.geaendert.emit();
    }
  }
}
