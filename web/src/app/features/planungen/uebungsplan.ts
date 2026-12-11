import { ChangeDetectionStrategy, Component, inject, resource, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meinePlanungenAbfragen } from '../../core/api/generiert/fn/planungen/meine-planungen-abfragen';
import { partnerplanungenAbfragen } from '../../core/api/generiert/fn/planungen/partnerplanungen-abfragen';
import { planungStarten } from '../../core/api/generiert/fn/planungen/planung-starten';
import { planungsanmeldungSetzen } from '../../core/api/generiert/fn/planungen/planungsanmeldung-setzen';
import { PlaneintragDto } from '../../core/api/generiert/models/planeintrag-dto';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Farbe nur als Hex-Wert in style-Attribute. */
export const farbe = (wert: string | null | undefined): string =>
  wert && /^#[0-9a-f]{3,8}$/i.test(wert) ? wert : '#888888';

/**
 * Übungsplan (UE-07) mit Anmeldung (UE-08) und, für die Übungsleitung, startbaren Planungen (UE-04). Ohne
 * Einträge bleibt die Karte weg.
 */
@Component({
  selector: 'sw-uebungsplan',
  imports: [TranslocoDirective, DatePipe, FormsModule, RouterLink, Karte, Meldung],
  template: `
    @if (daten.value(); as d) {
      @let partner = partnerplanungen.value() ?? [];
      @if (d.startbar.length || d.plan.length || partner.length) {
        <sw-karte *transloco="let t" [titel]="t('planungen.uebungsplan')" data-test="uebungsplan">
          @if (aktion.meldung(); as m) {
            <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
          }
          @if (d.startbar.length) {
            <h3>{{ t('planungen.startbar') }}</h3>
            @for (s of d.startbar; track s.id) {
              <div class="eintrag" [style.border-color]="farbe(s.typfarbe)">
                <b translate="no">{{ s.titel }}</b>
                <small>
                  · <span translate="no">{{ s.typname }}</span>
                  @if (s.beginn) {
                    · {{ s.beginn | date: 'short' }}
                  }
                </small>
                <p class="hinweis" translate="no">{{ s.meldung }}</p>
                <button
                  type="button"
                  class="primaer"
                  data-test="planung-starten"
                  [disabled]="aktion.laeuft()"
                  (click)="starten(s.id)"
                >
                  {{ t(nachfrage() === s.id ? 'planungen.wirklich_starten' : 'planungen.starten') }}
                </button>
              </div>
            }
          }
          @if (partner.length) {
            <h3>{{ t('planungen.partneruebungen') }}</h3>
            @for (e of partner; track $index) {
              <div class="eintrag" data-test="partnerplanung">
                <b translate="no">{{ e.titel }}</b>
                <small>
                  · <span translate="no">{{ e.organisation }}</span> ·
                  <span translate="no">{{ e.typname }}</span>
                  @if (e.beginn) {
                    · {{ e.beginn | date: 'short' }}
                  }
                  @if (e.ende) {
                    – {{ e.ende | date: 'short' }}
                  }
                  @if (e.ort) {
                    · <span translate="no">{{ e.ort }}</span>
                  }
                </small>
                <p class="hinweis" translate="no">{{ e.meldung }}</p>
                @if (e.angaben) {
                  <p class="angaben" translate="no">{{ e.angaben }}</p>
                }
                @if (e.gestartet) {
                  <p class="hinweis">{{ t('planungen.partner_laeuft') }}</p>
                }
              </div>
            }
          }
          @for (e of d.plan; track e.id) {
            <div class="eintrag" [style.border-color]="farbe(e.typfarbe)" data-test="planeintrag">
              <b translate="no">{{ e.titel }}</b>
              <small>
                · <span translate="no">{{ e.typname }}</span> · {{ e.beginn | date: 'short' }}
                @if (e.ende) {
                  – {{ e.ende | date: 'short' }}
                }
                @if (e.ort) {
                  · <span translate="no">{{ e.ort }}</span>
                }
              </small>
              @if (e.angaben) {
                <p class="angaben" translate="no">{{ e.angaben }}</p>
              }
              @if (e.laeuft && e.einsatzId) {
                <a [routerLink]="['/o', kontext.kennung(), 'einsaetze', e.einsatzId]">{{
                  t('planungen.zum_einsatz')
                }}</a>
              }
              @if (e.anmeldung; as a) {
                <p>
                  {{ t('planungen.antworten', { ja: a.ja, nein: a.nein }) }}
                  @if (a.schluss) {
                    · {{ t('planungen.schluss', { zeit: (a.schluss | date: 'short') }) }}
                  }
                  @if (a.meine !== null) {
                    ·
                    <b>{{ t(a.meine ? 'planungen.ich_komme' : 'planungen.ich_komme_nicht') }}</b>
                  }
                </p>
                @if (a.offen && a.darf) {
                  <div class="knoepfe">
                    <input
                      [name]="'bemerkung' + e.id"
                      maxlength="200"
                      [placeholder]="t('planungen.bemerkung')"
                      [ngModel]="bemerkungen()[e.id] ?? a.meineBemerkung ?? ''"
                      (ngModelChange)="bemerken(e.id, $event)"
                    />
                    <button type="button" data-test="anmelden" (click)="antworten(e, true)">
                      {{ t('planungen.teilnehmen') }}
                    </button>
                    <button type="button" (click)="antworten(e, false)">
                      {{ t('planungen.nicht_teilnehmen') }}
                    </button>
                    @if (a.meine !== null) {
                      <button type="button" (click)="antworten(e, null)">
                        {{ t('planungen.zurueckziehen') }}
                      </button>
                    }
                  </div>
                } @else if (!a.offen) {
                  <p class="hinweis">{{ t('planungen.anmeldung_geschlossen') }}</p>
                }
                @if (a.liste?.length) {
                  <details>
                    <summary>{{ t('planungen.anmeldungen') }}</summary>
                    <ul>
                      @for (x of a.liste; track x.kontoId) {
                        <li>
                          {{ x.teilnahme ? '✓' : '✕' }} <span translate="no">{{ x.name }}</span>
                          @if (x.bemerkung) {
                            – <i translate="no">{{ x.bemerkung }}</i>
                          }
                        </li>
                      }
                    </ul>
                  </details>
                }
              }
            </div>
          }
        </sw-karte>
      }
    }
  `,
  styles: `
    .eintrag {
      border-left: 4px solid;
      padding-left: 0.5rem;
      margin-bottom: 0.8rem;
    }
    .angaben {
      white-space: pre-line;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Uebungsplan {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly bemerkungen = signal<Record<string, string>>({});

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meinePlanungenAbfragen, { mandant }),
  });

  /** Gemeinsame Übungen von Partnerorganisationen, in denen ich Übungsleitung bin (PO-10, nur lesend). */
  protected readonly partnerplanungen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(partnerplanungenAbfragen, { mandant }),
  });

  protected bemerken(id: string, text: string): void {
    this.bemerkungen.update((b) => ({ ...b, [id]: text }));
  }

  protected async antworten(e: PlaneintragDto, teilnahme: boolean | null): Promise<void> {
    const bemerkung =
      teilnahme === null ? null : leer(this.bemerkungen()[e.id] ?? e.anmeldung?.meineBemerkung);
    await this.aktion.ausfuehren(null, () =>
      this.api.invoke(planungsanmeldungSetzen, {
        mandant: this.kontext.kennung(),
        id: e.id,
        body: { teilnahme, bemerkung },
      }),
    );
    this.daten.reload();
  }

  /** Zweiter Klick startet und öffnet den Einsatz. */
  protected async starten(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    this.nachfrage.set(null);
    const mandant = this.kontext.kennung();
    let einsatzId: string | null = null;
    const ok = await this.aktion.ausfuehren(null, async () => {
      einsatzId = (await this.api.invoke(planungStarten, { mandant, id })).einsatzId;
    });
    if (ok && einsatzId) {
      await this.router.navigate(['/o', mandant, 'einsaetze', einsatzId]);
    } else {
      this.daten.reload();
    }
  }
}
