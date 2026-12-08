import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { konzeptEntfernen } from '../../core/api/generiert/fn/konzepte/konzept-entfernen';
import { konzeptLaden } from '../../core/api/generiert/fn/konzepte/konzept-laden';
import { konzeptOffeneErledigen } from '../../core/api/generiert/fn/konzepte/konzept-offene-erledigen';
import { konzeptVorschlagVerwerfen } from '../../core/api/generiert/fn/konzepte/konzept-vorschlag-verwerfen';
import { EinsatzkonzeptDto } from '../../core/api/generiert/models/einsatzkonzept-dto';
import { EinsatzkonzepteDto } from '../../core/api/generiert/models/einsatzkonzepte-dto';
import { KonzeptelementDto } from '../../core/api/generiert/models/konzeptelement-dto';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { umschalten } from '../checklisten/checklisten-verwaltung';
import { reihenfolge } from './konzepte';

/**
 * Seitenfenster «Einsatzkonzepte» der Lagekarte (KZ-05 bis KZ-09): Vorschläge, Vorschau, Auswahl der Elemente
 * beim Laden, offene Nachrichten und Zuteilungen auslösen oder verwerfen, geladene Konzepte entfernen.
 */
@Component({
  selector: 'sw-konzepte-fenster',
  imports: [TranslocoDirective, DatePipe, NgTemplateOutlet, Meldung],
  template: `
    <div *transloco="let t" class="konzepte">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @for (k of wichtige(); track k.id) {
        <ng-container *ngTemplateOutlet="konzept; context: { $implicit: k }"></ng-container>
      }
      <ng-template #konzept let-k>
        <div class="konzept" [attr.data-test]="'konzept-' + k.zustand">
          <div class="kopf">
            <b translate="no">{{ k.name }}</b>
            <span class="chip">{{ t('konzepte.zustand_' + k.zustand) }}</span>
            @if (k.anschluss) {
              <span class="chip">{{ t('konzepte.anschlusskonzept') }}</span>
            }
            @if (k.trifft && k.zustand !== 'geladen') {
              <span class="chip">{{ t('konzepte.trifft') }}</span>
            }
          </div>
          @if (k.beschreibung) {
            <small translate="no">{{ k.beschreibung }}</small>
          }
          @if (k.zeit && k.zustand === 'geladen') {
            <small class="hinweis">{{
              t(k.automatisch ? 'konzepte.automatisch_geladen' : 'konzepte.geladen_um', {
                zeit: (k.zeit | date: 'HH:mm'),
              })
            }}</small>
          }
          @if (stand().leitung) {
            @if (k.offen.length) {
              <p class="hinweis">{{ t('konzepte.offen_hinweis') }}</p>
              @for (e of offeneElemente(k); track e.id) {
                <label>
                  <input
                    type="checkbox"
                    [checked]="wahl(k).includes(e.id)"
                    (change)="waehlen(k, e.id)"
                  />
                  {{ t('konzepte.art_' + e.art) }}
                  <span translate="no">{{ e.name || e.text }}</span>
                </label>
              }
              <div class="knoepfe">
                <button
                  class="haupt"
                  data-test="ausloesen"
                  [disabled]="aktion.laeuft()"
                  (click)="erledigen(k, true)"
                >
                  {{ t('konzepte.ausloesen') }}
                </button>
                <button [disabled]="aktion.laeuft()" (click)="erledigen(k, false)">
                  {{ t('konzepte.verwerfen') }}
                </button>
              </div>
            }
            @if (offen() === k.id) {
              <p class="hinweis">{{ t('konzepte.laden_hinweis') }}</p>
              @for (e of ladbar(k); track e.id) {
                <label>
                  <input
                    type="checkbox"
                    [checked]="wahl(k).includes(e.id)"
                    (change)="waehlen(k, e.id)"
                  />
                  {{ t('konzepte.art_' + e.art) }}
                  <span translate="no">{{ e.name || e.text }}</span>
                </label>
              } @empty {
                <p class="hinweis">{{ t('konzepte.alles_geladen') }}</p>
              }
            }
            <div class="knoepfe">
              @if (k.zustand !== 'geladen' || ladbar(k).length) {
                <button [attr.data-test]="'vorschau-' + k.zustand" (click)="aufklappen(k)">
                  {{ t(offen() === k.id ? 'konzepte.vorschau_aus' : 'konzepte.vorschau') }}
                </button>
              }
              @if (offen() === k.id && ladbar(k).length) {
                <button
                  class="haupt"
                  data-test="laden"
                  [disabled]="aktion.laeuft() || !wahl(k).length"
                  (click)="laden(k)"
                >
                  {{ t('konzepte.laden') }}
                </button>
              }
              @if (k.zustand === 'vorschlag') {
                <button data-test="vorschlag-verwerfen" (click)="verwerfen(k)">
                  {{ t('konzepte.vorschlag_verwerfen') }}
                </button>
              }
              @if (k.zustand === 'geladen') {
                <button class="gefahr" data-test="entfernen" (click)="entfernen(k)">
                  {{
                    t(nachfrage() === k.id ? 'konzepte.wirklich_entfernen' : 'konzepte.entfernen')
                  }}
                </button>
              }
            </div>
          }
        </div>
      </ng-template>
      @if (weitere().length) {
        <details>
          <summary>{{ t('konzepte.weitere', { anzahl: weitere().length }) }}</summary>
          @for (k of weitere(); track k.id) {
            <ng-container *ngTemplateOutlet="konzept; context: { $implicit: k }"></ng-container>
          }
        </details>
      }
      @if (!wichtige().length && !weitere().length) {
        <p class="hinweis">{{ t('konzepte.keine_im_einsatz') }}</p>
      }
    </div>
  `,
  styles: `
    .konzept {
      display: grid;
      gap: 0.25rem;
      border-bottom: 1px solid var(--rand, #ddd);
      padding: 0.5rem 0;
    }
    .kopf {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
      align-items: center;
    }
    label {
      display: block;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class KonzepteFenster {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  readonly einsatzId = input.required<string>();
  readonly stand = input.required<EinsatzkonzepteDto>();
  readonly geaendert = output<EinsatzkonzepteDto>();
  /** Konzept, das die Karte gestrichelt zeigt (KZ-05). */
  readonly vorschau = output<string | null>();
  protected readonly aktion = new Aktion();
  protected readonly offen = signal<string | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  private readonly auswahl = signal<Record<string, string[]>>({});

  /** Vorschläge, geladene und im Geltungsbereich; die übrigen eingeklappt. */
  protected readonly wichtige = computed(() =>
    reihenfolge(this.stand().konzepte).filter((k) => k.zustand !== 'passend' || k.trifft),
  );
  protected readonly weitere = computed(() =>
    this.stand().konzepte.filter((k) => k.zustand === 'passend' && !k.trifft),
  );

  protected ladbar(k: EinsatzkonzeptDto): KonzeptelementDto[] {
    return k.elemente.filter((e) => !k.geladen.includes(e.id) && !k.offen.includes(e.id));
  }

  protected offeneElemente(k: EinsatzkonzeptDto): KonzeptelementDto[] {
    return k.elemente.filter((e) => k.offen.includes(e.id));
  }

  protected wahl(k: EinsatzkonzeptDto): string[] {
    const w = this.auswahl()[k.id];
    if (w) {
      return w;
    }
    if (this.offen() === k.id) {
      return this.ladbar(k)
        .filter((e) => e.vorausgewaehlt)
        .map((e) => e.id);
    }
    return [...k.offen];
  }

  protected waehlen(k: EinsatzkonzeptDto, id: string): void {
    this.auswahl.update((a) => ({ ...a, [k.id]: umschalten(this.wahl(k), id) }));
  }

  protected aufklappen(k: EinsatzkonzeptDto): void {
    const neu = this.offen() === k.id ? null : k.id;
    this.offen.set(neu);
    this.auswahl.set({});
    this.vorschau.emit(neu);
  }

  private async ausfuehren(erfolg: string | null, f: () => Promise<EinsatzkonzepteDto>) {
    let neu: EinsatzkonzepteDto | null = null;
    if (await this.aktion.ausfuehren(erfolg, async () => (neu = await f()))) {
      this.auswahl.set({});
      this.geaendert.emit(neu!);
    }
  }

  private params(k: EinsatzkonzeptDto) {
    return { mandant: this.kontext.kennung(), einsatzId: this.einsatzId(), konzeptId: k.id };
  }

  protected async laden(k: EinsatzkonzeptDto): Promise<void> {
    const elemente = this.wahl(k);
    await this.ausfuehren('konzepte.geladen', () =>
      this.api.invoke(konzeptLaden, { ...this.params(k), body: { elemente } }),
    );
    this.offen.set(null);
    this.vorschau.emit(null);
  }

  protected erledigen(k: EinsatzkonzeptDto, ausloesen: boolean): Promise<void> {
    const elemente = this.wahl(k).filter((id) => k.offen.includes(id));
    return this.ausfuehren(ausloesen ? 'konzepte.ausgeloest' : null, () =>
      this.api.invoke(konzeptOffeneErledigen, {
        ...this.params(k),
        body: { elemente, ausloesen },
      }),
    );
  }

  protected verwerfen(k: EinsatzkonzeptDto): Promise<void> {
    return this.ausfuehren(null, () => this.api.invoke(konzeptVorschlagVerwerfen, this.params(k)));
  }

  /** Zweiter Klick entfernt (KZ-09). */
  protected async entfernen(k: EinsatzkonzeptDto): Promise<void> {
    if (this.nachfrage() !== k.id) {
      this.nachfrage.set(k.id);
      return;
    }
    this.nachfrage.set(null);
    await this.ausfuehren('konzepte.entfernt', () =>
      this.api.invoke(konzeptEntfernen, this.params(k)),
    );
  }
}
