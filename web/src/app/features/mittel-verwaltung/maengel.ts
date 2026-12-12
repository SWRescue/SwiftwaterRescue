import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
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
import { fahrzeugBereitschaft } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeug-bereitschaft';
import { maengelAbfragen } from '../../core/api/generiert/fn/mittel-verwaltung/maengel-abfragen';
import { mangelAendern } from '../../core/api/generiert/fn/mittel-verwaltung/mangel-aendern';
import { mangelBeheben } from '../../core/api/generiert/fn/mittel-verwaltung/mangel-beheben';
import { mangelErfassen } from '../../core/api/generiert/fn/mittel-verwaltung/mangel-erfassen';
import { mangelLoeschen } from '../../core/api/generiert/fn/mittel-verwaltung/mangel-loeschen';
import { mangelOeffnen } from '../../core/api/generiert/fn/mittel-verwaltung/mangel-oeffnen';
import { MangelDto } from '../../core/api/generiert/models/mangel-dto';
import { MangelfahrzeugDto } from '../../core/api/generiert/models/mangelfahrzeug-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';

interface MangelEntwurf {
  id: string | null;
  fahrzeugId: string;
  text: string;
  einsatzrelevant: boolean;
}

interface Abschluss {
  id: string;
  bemerkung: string;
}

interface Bereitschaft {
  fahrzeugId: string;
  grund: string;
}

/**
 * Verwaltung «Mängel» (CL-08, CL-09) mit dem Recht «Checklisten verwalten»: Mängel je Fahrzeug erfassen, beheben und
 * wieder öffnen; Fahrzeuge als nicht einsatzbereit markieren. Behobene Mängel bleiben 90 Tage sichtbar.
 */
@Component({
  selector: 'sw-maengel',
  imports: [AenderungenMelden, TranslocoDirective, FormsModule, DatePipe, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <div class="knoepfe">
        <h2>{{ t('mangel.titel') }}</h2>
        @if (fahrzeuge().length) {
          <button type="button" (click)="neu()" data-test="mangel-neu">
            {{ t('mangel.neu') }}
          </button>
        }
      </div>
      <p class="hinweis">{{ t('mangel.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (liste.error()) {
        <sw-meldung>{{ t(fehler(liste.error())) }}</sw-meldung>
      }
      @if (entwurf(); as e) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="speichern(e)" data-test="mangel-form">
            <label class="feld">
              {{ t('mangel.fahrzeug') }}
              <select name="fz" [(ngModel)]="e.fahrzeugId" required>
                @for (f of fahrzeuge(); track f.id) {
                  <option [ngValue]="f.id" translate="no">{{ f.name }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('mangel.text') }}
              <textarea name="text" [(ngModel)]="e.text" required maxlength="500"></textarea>
            </label>
            <label class="feld zeile">
              <input name="rel" type="checkbox" [(ngModel)]="e.einsatzrelevant" />
              {{ t('mangel.einsatzrelevant') }}
            </label>
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="entwurf.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
      @if (abschluss(); as a) {
        <sw-karte [titel]="t('mangel.beheben')">
          <form swAenderungen (ngSubmit)="beheben(a)" data-test="beheben-form">
            <label class="feld">
              {{ t('mangel.bemerkung') }}
              <textarea name="bem" [(ngModel)]="a.bemerkung" maxlength="500"></textarea>
            </label>
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('mangel.beheben') }}
              </button>
              <button type="button" (click)="abschluss.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
      @if (bereitschaft(); as b) {
        <sw-karte [titel]="t('mangel.nicht_einsatzbereit')">
          <form swAenderungen (ngSubmit)="bereitschaftSpeichern(b)" data-test="bereitschaft-form">
            <label class="feld">
              {{ t('mangel.grund') }}
              <input name="grund" [(ngModel)]="b.grund" required maxlength="200" />
            </label>
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="bereitschaft.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
      @for (f of fahrzeuge(); track f.id) {
        <sw-karte>
          <div class="knoepfe">
            <h3>
              <span class="punkt" [style.background]="farbe(f.farbe)"></span>
              <span translate="no">{{ f.name }}</span>
            </h3>
            @if (f.nichtEinsatzbereit) {
              <span class="chip warnung"
                >{{ t('mangel.nicht_einsatzbereit') }}:
                <span translate="no">{{ f.nichtEinsatzbereit }}</span></span
              >
              <button
                type="button"
                (click)="einsatzbereit(f.id)"
                [disabled]="aktion.laeuft()"
                [attr.data-test]="'bereit-' + f.id"
              >
                {{ t('mangel.einsatzbereit') }}
              </button>
            } @else {
              <button
                type="button"
                (click)="bereitschaft.set({ fahrzeugId: f.id, grund: '' })"
                [attr.data-test]="'nicht-bereit-' + f.id"
              >
                {{ t('mangel.als_nicht_einsatzbereit') }}
              </button>
            }
          </div>
          <table class="liste">
            <tbody>
              @for (m of maengelVon(f); track m.id) {
                <tr [class.erledigt]="m.behoben">
                  <td>
                    <span translate="no">{{ m.text }}</span>
                    @if (m.einsatzrelevant) {
                      <span class="chip warnung">{{ t('mangel.einsatzrelevant') }}</span>
                    }
                    <br />
                    <small class="hinweis"
                      >{{ m.erfasst | date: 'dd.MM.yyyy' }}
                      <span translate="no">{{ m.erfasstVon }}</span></small
                    >
                    @if (m.behoben) {
                      <br />
                      <small class="hinweis"
                        >{{ t('mangel.behoben_am') }} {{ m.behoben | date: 'dd.MM.yyyy' }}
                        <span translate="no">{{ m.behobenVon }}</span>
                        @if (m.bemerkung) {
                          – <span translate="no">{{ m.bemerkung }}</span>
                        }
                      </small>
                    }
                  </td>
                  <td>
                    @if (m.behoben) {
                      <button type="button" (click)="oeffnen(m.id)" [disabled]="aktion.laeuft()">
                        {{ t('mangel.oeffnen') }}
                      </button>
                    } @else {
                      <button
                        type="button"
                        (click)="abschluss.set({ id: m.id, bemerkung: '' })"
                        [attr.data-test]="'beheben-' + m.id"
                      >
                        {{ t('mangel.beheben') }}
                      </button>
                      <button type="button" (click)="bearbeiten(m)">
                        {{ t('organisation.bearbeiten') }}
                      </button>
                    }
                    <button
                      class="gefahr"
                      type="button"
                      [disabled]="aktion.laeuft()"
                      (click)="loeschen(m.id)"
                    >
                      {{
                        t(
                          nachfrage() === m.id
                            ? 'allgemein.wirklich_loeschen'
                            : 'allgemein.loeschen'
                        )
                      }}
                    </button>
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td class="hinweis">{{ t('mangel.keine') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </sw-karte>
      } @empty {
        @if (liste.hasValue()) {
          <p class="hinweis">{{ t('fahrzeug.keine') }}</p>
        }
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Maengel {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;

  protected readonly entwurf = signal<MangelEntwurf | null>(null);
  protected readonly abschluss = signal<Abschluss | null>(null);
  protected readonly bereitschaft = signal<Bereitschaft | null>(null);
  protected readonly nachfrage = signal<string | null>(null);

  protected readonly liste = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(maengelAbfragen, { mandant }),
  });
  protected readonly fahrzeuge = computed(() => this.liste.value()?.fahrzeuge ?? []);

  protected maengelVon(f: MangelfahrzeugDto): MangelDto[] {
    return (this.liste.value()?.maengel ?? []).filter((m) => m.fahrzeugId === f.id);
  }

  protected neu(): void {
    this.entwurf.set({
      id: null,
      fahrzeugId: this.fahrzeuge()[0]?.id ?? '',
      text: '',
      einsatzrelevant: false,
    });
  }

  protected bearbeiten(m: MangelDto): void {
    this.entwurf.set({
      id: m.id,
      fahrzeugId: m.fahrzeugId,
      text: m.text,
      einsatzrelevant: m.einsatzrelevant,
    });
  }

  private async ausfuehren(erfolg: string, aufgabe: () => Promise<unknown>): Promise<void> {
    if (await this.aktion.ausfuehren(erfolg, aufgabe)) {
      this.entwurf.set(null);
      this.abschluss.set(null);
      this.bereitschaft.set(null);
      this.nachfrage.set(null);
      this.liste.reload();
    }
  }

  protected speichern(e: MangelEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      fahrzeugId: e.fahrzeugId,
      text: e.text.trim(),
      einsatzrelevant: e.einsatzrelevant,
    };
    return this.ausfuehren('organisation.gespeichert', () =>
      e.id
        ? this.api.invoke(mangelAendern, { mandant, id: e.id, body })
        : this.api.invoke(mangelErfassen, { mandant, body }),
    );
  }

  protected beheben(a: Abschluss): Promise<void> {
    return this.ausfuehren('mangel.behoben', () =>
      this.api.invoke(mangelBeheben, {
        mandant: this.kontext.kennung(),
        id: a.id,
        body: { bemerkung: leer(a.bemerkung) },
      }),
    );
  }

  protected oeffnen(id: string): Promise<void> {
    return this.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(mangelOeffnen, { mandant: this.kontext.kennung(), id }),
    );
  }

  protected async loeschen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    await this.ausfuehren('mangel.geloescht', () =>
      this.api.invoke(mangelLoeschen, { mandant: this.kontext.kennung(), id }),
    );
  }

  protected bereitschaftSpeichern(b: Bereitschaft): Promise<void> {
    return this.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(fahrzeugBereitschaft, {
        mandant: this.kontext.kennung(),
        id: b.fahrzeugId,
        body: { grund: b.grund.trim() },
      }),
    );
  }

  protected einsatzbereit(id: string): Promise<void> {
    return this.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(fahrzeugBereitschaft, {
        mandant: this.kontext.kennung(),
        id,
        body: { grund: null },
      }),
    );
  }
}
