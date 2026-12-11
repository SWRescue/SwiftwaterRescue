import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  output,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { assistentFragen } from '../../core/api/generiert/fn/assistent/assistent-fragen';
import { assistentModiAbfragen } from '../../core/api/generiert/fn/assistent/assistent-modi-abfragen';
import type { AssistentAntwortDto } from '../../core/api/generiert/models';
import { fehlerSchluessel } from '../../core/fehler';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { BEGLEITEND_MS, verlaufFuer, type Wortwechsel } from './assistent';

/**
 * Fenster des AI-Assistenten für eine Ansicht (AI-02 bis AI-04, AI-08): feste Aufgabe mit optionalem Wunsch,
 * Vorschlag zum Kopieren, Übernehmen oder Verwerfen und freie Fragen mit Verlauf (nur im Fenster).
 * Ohne Freigabe erscheint nichts. «Begleitend» bereitet den Vorschlag beim Öffnen vor.
 */
@Component({
  selector: 'sw-assistent',
  imports: [TranslocoDirective, FormsModule, Meldung],
  template: `
    @if (sichtbar()) {
      <div class="assistent" *transloco="let t">
        @if (!offen() && !immerOffen()) {
          <button type="button" (click)="oeffnen()" data-test="assistent-oeffnen">
            ✨ {{ t('assistent.oeffnen') }}
          </button>
        } @else {
          <div class="fenster" role="region" [attr.aria-label]="t('assistent.titel')">
            <div class="kopf">
              <strong>✨ {{ t('assistent.funktion.' + funktion()) }}</strong>
              @if (!immerOffen()) {
                <button
                  type="button"
                  class="schliessen"
                  (click)="offen.set(false)"
                  [attr.aria-label]="t('allgemein.schliessen')"
                >
                  ×
                </button>
              }
            </div>
            @if (aufgabe()) {
              <label class="feld">
                {{ t('assistent.wunsch') }}
                <input
                  name="wunsch"
                  [(ngModel)]="wunsch"
                  maxlength="2000"
                  [placeholder]="t('assistent.wunsch_beispiel')"
                  data-test="assistent-wunsch"
                />
              </label>
              <button
                type="button"
                [disabled]="laeuft()"
                (click)="erstellen()"
                data-test="assistent-erstellen"
              >
                {{ t('assistent.erstellen') }}
              </button>
            }
            @if (laeuft()) {
              <p class="hinweis" aria-live="polite">{{ t('assistent.denkt') }}</p>
            }
            @if (fehler(); as f) {
              <sw-meldung art="fehler" data-test="assistent-fehler">{{ t(f) }}</sw-meldung>
            }
            @if (vorschlag(); as v) {
              <div class="vorschlag" data-test="assistent-vorschlag">
                <p class="hinweis">
                  {{ t('assistent.vorschlag_hinweis') }}
                  @if (v.anonymisiert) {
                    {{ t('assistent.anonymisiert') }}
                  }
                </p>
                <div class="text" translate="no">{{ v.text }}</div>
                <div class="knoepfe">
                  <button type="button" (click)="kopieren(v.text)" data-test="assistent-kopieren">
                    {{ kopiert() ? t('assistent.kopiert') : t('assistent.kopieren') }}
                  </button>
                  @if (v.felder && uebernehmbar()) {
                    <button
                      type="button"
                      (click)="uebernehmen(v)"
                      data-test="assistent-uebernehmen"
                    >
                      {{ t('assistent.uebernehmen') }}
                    </button>
                  }
                  <button
                    type="button"
                    (click)="vorschlag.set(null)"
                    data-test="assistent-verwerfen"
                  >
                    {{ t('assistent.verwerfen') }}
                  </button>
                </div>
              </div>
            }
            @if (fragenErlaubt()) {
              <div class="fragen">
                @for (w of verlauf(); track $index) {
                  <p class="frage" translate="no">{{ w.frage }}</p>
                  <div class="text" translate="no">{{ w.antwort }}</div>
                }
                <label class="feld">
                  {{ t('assistent.frage') }}
                  <textarea
                    name="frage"
                    rows="2"
                    maxlength="2000"
                    [(ngModel)]="frage"
                    data-test="assistent-frage"
                  ></textarea>
                </label>
                <div class="knoepfe">
                  <button
                    type="button"
                    [disabled]="laeuft() || !frage().trim()"
                    (click)="fragen()"
                    data-test="assistent-fragen"
                  >
                    {{ t('assistent.senden') }}
                  </button>
                  @if (verlauf().length) {
                    <button type="button" (click)="verlauf.set([])">
                      {{ t('assistent.neu') }}
                    </button>
                  }
                </div>
              </div>
            }
            <p class="hinweis klein">{{ t('assistent.modell_hinweis', { modell: modell() }) }}</p>
          </div>
        }
      </div>
    }
  `,
  styles: `
    .fenster {
      border: 1px solid var(--line);
      border-radius: 8px;
      padding: 0.6rem 0.8rem;
      background: var(--card);
      margin-block: 0.5rem;
    }
    .kopf {
      display: flex;
      justify-content: space-between;
      align-items: center;
    }
    .schliessen {
      background: none;
      border: none;
      font-size: 1.3rem;
      cursor: pointer;
    }
    .text {
      white-space: pre-wrap;
      overflow-wrap: anywhere;
      margin-block: 0.4rem;
    }
    .frage {
      font-weight: 600;
      margin-bottom: 0;
    }
    .knoepfe {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
    }
    .klein {
      font-size: 0.8rem;
    }
    textarea,
    input {
      font-size: 16px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistentFenster {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);

  /** Feste Aufgabe der Ansicht (sit, log, aar, stats); «chat» nur für freie Fragen. */
  readonly funktion = input.required<string>();
  /** Einsatz der Ansicht; ohne Einsatz gilt die Freigabe der Verwaltung. */
  readonly einsatzId = input<string | null>(null);
  /** Unter «Meine Einsätze» (Log nach der eigenen Einsicht). */
  readonly meine = input(false);
  /** Vorschläge je Feld lassen sich übernehmen (AAR). */
  readonly uebernehmbar = input(false);
  /** Freie Fragen in diesem Fenster anbieten (sonst nur die feste Aufgabe). */
  readonly mitFragen = input(true);
  /** Nur der Knopf: öffnet das Fenster anderswo (Menü der Lagekarte). */
  readonly nurKnopf = input(false);
  /** Ohne Knopf, gleich offen (im Seitenfenster). */
  readonly immerOffen = input(false);
  /** Knopf im Modus «nur Knopf» gedrückt. */
  readonly geoeffnet = output();
  /** Übernommene Feldentwürfe (Feld-ID → Text). */
  readonly uebernommen = output<Record<string, string>>();

  protected readonly offen = signal(false);
  protected readonly laeuft = signal(false);
  protected readonly fehler = signal<string | null>(null);
  protected readonly vorschlag = signal<AssistentAntwortDto | null>(null);
  protected readonly verlauf = signal<Wortwechsel[]>([]);
  protected readonly wunsch = signal('');
  protected readonly frage = signal('');
  protected readonly kopiert = signal(false);
  protected readonly modell = signal('');
  private letzteBegleitung = 0;
  private begleitet = false;

  private readonly modi = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      return mandant ? { mandant, einsatz: this.einsatzId() ?? undefined } : undefined;
    },
    loader: ({ params }) => this.api.invoke(assistentModiAbfragen, params),
  });

  private modus(funktion: string): string {
    const m = this.modi.value();
    return m?.bereit ? (m.modi[funktion] ?? 'Aus') : 'Aus';
  }

  protected readonly aufgabe = computed(
    () => this.funktion() !== 'chat' && this.modus(this.funktion()) !== 'Aus',
  );
  protected readonly fragenErlaubt = computed(
    () => this.mitFragen() && this.modus('chat') !== 'Aus',
  );
  protected readonly sichtbar = computed(() => this.aufgabe() || this.fragenErlaubt());
  private readonly begleitend = computed(() => this.modus(this.funktion()) === 'Begleitend');

  constructor() {
    // Begleitend: Vorschlag beim Öffnen der Ansicht vorbereiten und in der Lage regelmässig auffrischen.
    effect(() => {
      if (this.begleitend() && !this.begleitet && !this.nurKnopf()) {
        this.begleitet = true;
        this.offen.set(true);
        void this.erstellen(true);
      }
    });
    const zeitgeber = setInterval(() => {
      if (
        this.begleitend() &&
        !this.nurKnopf() &&
        this.funktion() === 'sit' &&
        document.visibilityState === 'visible' &&
        Date.now() - this.letzteBegleitung >= BEGLEITEND_MS
      ) {
        void this.erstellen(true);
      }
    }, BEGLEITEND_MS);
    inject(DestroyRef).onDestroy(() => clearInterval(zeitgeber));
  }

  protected oeffnen(): void {
    if (this.nurKnopf()) {
      this.geoeffnet.emit();
    } else {
      this.offen.set(true);
    }
  }

  protected async erstellen(begleitend = false): Promise<void> {
    if (begleitend) {
      this.letzteBegleitung = Date.now();
    }
    const antwort = await this.senden({
      funktion: this.funktion(),
      wunsch: this.wunsch().trim() || null,
      frage: null,
      ueber: null,
      verlauf: null,
      begleitend,
    });
    if (antwort) {
      this.vorschlag.set(antwort);
    }
  }

  protected async fragen(): Promise<void> {
    const frage = this.frage().trim();
    if (!frage) {
      return;
    }
    const ueber = this.funktion() === 'chat' ? null : this.funktion();
    const antwort = await this.senden({
      funktion: 'chat',
      wunsch: null,
      frage,
      ueber,
      verlauf: verlaufFuer(this.verlauf()),
      begleitend: false,
    });
    if (antwort) {
      this.verlauf.update((v) => [...v, { frage, antwort: antwort.text }]);
      this.frage.set('');
    }
  }

  private async senden(teil: {
    funktion: string;
    wunsch: string | null;
    frage: string | null;
    ueber: string | null;
    verlauf: Wortwechsel[] | null;
    begleitend: boolean;
  }): Promise<AssistentAntwortDto | null> {
    this.laeuft.set(true);
    this.fehler.set(null);
    try {
      const antwort = await this.api.invoke(assistentFragen, {
        mandant: this.kontext.kennung(),
        body: {
          ...teil,
          einsatzId: this.einsatzId(),
          meine: this.meine(),
          sprache: this.transloco.getActiveLang(),
        },
      });
      this.modell.set(antwort.modell);
      return antwort;
    } catch (e) {
      this.fehler.set(fehlerSchluessel(e));
      return null;
    } finally {
      this.laeuft.set(false);
    }
  }

  protected async kopieren(text: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      this.kopiert.set(true);
      setTimeout(() => this.kopiert.set(false), 2000);
    } catch {
      this.fehler.set('assistent.kopieren_fehler');
    }
  }

  protected uebernehmen(v: AssistentAntwortDto): void {
    if (v.felder) {
      this.uebernommen.emit({ ...v.felder });
      this.vorschlag.set(null);
    }
  }
}
