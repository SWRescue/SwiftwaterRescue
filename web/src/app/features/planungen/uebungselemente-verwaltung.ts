import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { uebungselementAendern } from '../../core/api/generiert/fn/planungen/uebungselement-aendern';
import { uebungselementAnlegen } from '../../core/api/generiert/fn/planungen/uebungselement-anlegen';
import { uebungselementLoeschen } from '../../core/api/generiert/fn/planungen/uebungselement-loeschen';
import { uebungselementeAbfragen } from '../../core/api/generiert/fn/planungen/uebungselemente-abfragen';
import { PlanungsauswahlDto } from '../../core/api/generiert/models/planungsauswahl-dto';
import { UebungselementAnfrage } from '../../core/api/generiert/models/uebungselement-anfrage';
import { UebungselementDto } from '../../core/api/generiert/models/uebungselement-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { ART_LISTE, ARTEN, Elementart, elementTitel } from './uebungselemente';

/** Element im Formular; Zahlen als Text der Eingabefelder, ohne Id = neu. */
export interface ElementEntwurf {
  id: string | null;
  art: Elementart;
  ort: string;
  vorlauf: string;
  automatisch: string;
  meldung: string;
  bezugId: string;
  name: string;
  beschreibung: string;
  kuerzel: string;
  farbe: string;
  spezialrolleId: string;
  vorlageId: string;
}

export function neuesElement(): ElementEntwurf {
  return {
    id: null,
    art: 'pls',
    ort: '',
    vorlauf: '',
    automatisch: '',
    meldung: '',
    bezugId: '',
    name: '',
    beschreibung: '',
    kuerzel: '',
    farbe: '#2e7d32',
    spezialrolleId: '',
    vorlageId: '',
  };
}

const text = (v: unknown): string => (v === null || v === undefined ? '' : String(v));

export function elementEntwurfAus(e: UebungselementDto): ElementEntwurf {
  const d = e.daten;
  return {
    id: e.id,
    art: d.art as Elementart,
    ort: d.breite !== null && d.laenge !== null ? `${d.breite}, ${d.laenge}` : '',
    vorlauf: text(d.vorlauf),
    automatisch: text(d.automatisch),
    meldung: d.meldung ?? '',
    bezugId: d.bezugId ?? '',
    name: d.name ?? '',
    beschreibung: d.beschreibung ?? '',
    kuerzel: d.kuerzel ?? '',
    farbe: d.farbe ?? '#2e7d32',
    spezialrolleId: d.spezialrolleId ?? '',
    vorlageId: d.vorlageId ?? '',
  };
}

/** «47.1, 8.2» (auch aus Kartendiensten kopiert) in Breite und Länge; sonst leer. */
export function ortLesen(s: string): [number, number] | null {
  const m = /^\s*(-?\d+(?:\.\d+)?)\s*[,;\s]\s*(-?\d+(?:\.\d+)?)\s*$/.exec(s);
  return m ? [Number(m[1]), Number(m[2])] : null;
}

const zahl = (s: string): number | null => (s.trim() === '' ? null : Number(s));

/** Anfrage an den Server; Felder, die zur Art nicht passen, fallen weg. */
export function elementAnfrage(f: ElementEntwurf): UebungselementAnfrage {
  const ort = f.art === 'extern_weg' ? null : ortLesen(f.ort);
  const ext = f.art === 'extern';
  const person = ext || f.art === 'rettling' || (f.art === 'sichtung' && !f.bezugId);
  return {
    art: f.art,
    breite: ort?.[0] ?? null,
    laenge: ort?.[1] ?? null,
    vorlauf: f.art === 'pls' || f.art === 'sichtung' ? zahl(f.vorlauf) : null,
    automatisch: zahl(f.automatisch),
    meldung: leer(f.meldung),
    bezugId: f.art === 'sichtung' || f.art === 'extern_weg' ? leer(f.bezugId) : null,
    name: person ? leer(f.name) : null,
    beschreibung: person ? leer(f.beschreibung) : null,
    kuerzel: ext ? leer(f.kuerzel) : null,
    farbe: ext ? leer(f.farbe) : null,
    spezialrolleId: ext ? leer(f.spezialrolleId) : null,
    vorlageId: ext ? leer(f.vorlageId) : null,
  };
}

/**
 * Übungselemente einer Planung (UE-02, UE-03): PLS, Rettling, Sichtung, externe Einsatzkraft und deren Abzug,
 * je mit Standort, Meldung und automatischer Freigabe nach dem Start.
 */
@Component({
  selector: 'sw-uebungselemente-verwaltung',
  imports: [AenderungenMelden, Zahlbereich, TranslocoDirective, FormsModule, DatePipe, Meldung],
  template: `
    <div *transloco="let t" data-test="elemente">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (liste.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      <ul class="elemente">
        @for (e of elemente(); track e.id) {
          <li>
            <span class="art" [style.background]="farbe(e)">{{ symbol(e) }}</span>
            <span translate="no">{{ titel(e) }}</span>
            <small>
              @if (e.daten.automatisch !== null) {
                · {{ t('uebung.automatisch', { n: e.daten.automatisch }) }}
              } @else {
                · {{ t('uebung.von_hand') }}
              }
              @if (e.freigegeben) {
                · {{ t('uebung.freigegeben', { zeit: (e.freigegeben | date: 'short') }) }}
              }
            </small>
            @if (!e.freigegeben) {
              <button type="button" (click)="entwurf.set(aus(e))">
                {{ t('allgemein.bearbeiten') }}
              </button>
              @if (!e.referenziert) {
                <button type="button" class="gefahr" (click)="loeschen(e)">
                  {{
                    t(nachfrage() === e.id ? 'allgemein.wirklich_loeschen' : 'allgemein.loeschen')
                  }}
                </button>
              }
            }
          </li>
        } @empty {
          <li class="hinweis">{{ t('uebung.keine') }}</li>
        }
      </ul>
      @if (!entwurf()) {
        <button type="button" data-test="neues-element" (click)="entwurf.set(neu())">
          {{ t('uebung.neues_element') }}
        </button>
      }

      @if (entwurf(); as f) {
        <form swAenderungen (ngSubmit)="speichern(f)" data-test="element-form">
          <label class="feld">
            {{ t('uebung.art_feld') }}
            <select name="art" [(ngModel)]="f.art" [disabled]="!!f.id">
              @for (a of arten; track a) {
                <option [value]="a">{{ t('uebung.art.' + a) }}</option>
              }
            </select>
          </label>
          @if (f.art === 'sichtung' || f.art === 'extern_weg') {
            <label class="feld">
              {{ t(f.art === 'sichtung' ? 'uebung.bezug_rettling' : 'uebung.bezug_extern') }}
              <select name="bezug" [(ngModel)]="f.bezugId" [required]="f.art === 'extern_weg'">
                @if (f.art === 'sichtung') {
                  <option value="">{{ t('uebung.neuer_rettling') }}</option>
                }
                @for (e of bezuege(f); track e.id) {
                  <option [value]="e.id" translate="no">{{ titel(e) }}</option>
                }
              </select>
            </label>
          }
          @if (f.art !== 'extern_weg') {
            <label class="feld">
              {{ t('uebung.ort') }}
              <input
                name="ort"
                required
                placeholder="47.3769, 8.5417"
                pattern="^\\s*-?\\d+(\\.\\d+)?\\s*[,;\\s]\\s*-?\\d+(\\.\\d+)?\\s*$"
                [(ngModel)]="f.ort"
              />
              <small class="hinweis">{{ t('uebung.ort_hinweis') }}</small>
            </label>
          }
          @if (f.art === 'pls' || f.art === 'sichtung') {
            <label class="feld">
              {{ t('uebung.vorlauf') }}
              <input name="vorlauf" type="number" min="0" max="1440" [(ngModel)]="f.vorlauf" />
              <small class="hinweis">{{ t('uebung.vorlauf_hinweis') }}</small>
            </label>
          }
          @if (person(f)) {
            <label class="feld">
              {{ t('uebung.name') }}
              <input
                name="name"
                maxlength="100"
                [required]="f.art === 'extern'"
                [(ngModel)]="f.name"
              />
            </label>
            <label class="feld">
              {{ t('uebung.beschreibung') }}
              <textarea name="beschreibung" maxlength="500" [(ngModel)]="f.beschreibung"></textarea>
            </label>
          }
          @if (f.art === 'extern') {
            <label class="feld">
              {{ t('uebung.kuerzel') }}
              <input name="kuerzel" maxlength="6" [(ngModel)]="f.kuerzel" />
            </label>
            <label class="feld">
              {{ t('uebung.farbe') }}
              <input name="farbe" type="color" [(ngModel)]="f.farbe" />
            </label>
            <label class="feld">
              {{ t('uebung.spezialrolle') }}
              <select name="rolle" [(ngModel)]="f.spezialrolleId">
                <option value="">–</option>
                @for (r of auswahl()?.spezialrollen ?? []; track r.id) {
                  <option [value]="r.id" translate="no">{{ r.name }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('uebung.vorlage') }}
              <select name="vorlage" [(ngModel)]="f.vorlageId">
                <option value="">–</option>
                @for (v of auswahl()?.vorlagen ?? []; track v.id) {
                  <option [value]="v.id" translate="no">{{ v.name }}</option>
                }
              </select>
            </label>
          }
          <label class="feld">
            {{ t('uebung.meldung') }}
            <textarea name="meldung" maxlength="500" [(ngModel)]="f.meldung"></textarea>
          </label>
          <label class="feld">
            {{ t('uebung.automatisch_feld') }}
            <input
              name="automatisch"
              type="number"
              min="0"
              max="1440"
              [(ngModel)]="f.automatisch"
            />
            <small class="hinweis">{{ t('uebung.automatisch_hinweis') }}</small>
          </label>
          <div class="knoepfe">
            <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
              {{ t('allgemein.speichern') }}
            </button>
            <button type="button" (click)="entwurf.set(null)">
              {{ t('allgemein.abbrechen') }}
            </button>
          </div>
        </form>
      }
    </div>
  `,
  styles: `
    .elemente {
      list-style: none;
      padding: 0;
    }
    .elemente li {
      margin: 0.3rem 0;
    }
    .art {
      display: inline-block;
      width: 1.4rem;
      text-align: center;
      color: #fff;
      border-radius: 50%;
      font-weight: bold;
      margin-right: 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class UebungselementeVerwaltung {
  readonly planungId = input.required<string>();
  readonly auswahl = input<PlanungsauswahlDto | undefined>();

  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly arten = ART_LISTE;
  protected readonly neu = neuesElement;
  protected readonly aus = elementEntwurfAus;
  protected readonly entwurf = signal<ElementEntwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);

  protected readonly liste = resource({
    params: () => ({ mandant: this.kontext.kennung(), id: this.planungId() }),
    loader: ({ params }) => this.api.invoke(uebungselementeAbfragen, params),
  });

  protected readonly elemente = computed(() => this.liste.value() ?? []);

  protected titel(e: UebungselementDto): string {
    return elementTitel(e, this.elemente(), (k) => this.transloco.translate(k));
  }

  protected symbol(e: UebungselementDto): string {
    return ARTEN[e.daten.art as Elementart]?.symbol ?? '?';
  }

  protected farbe(e: UebungselementDto): string {
    return ARTEN[e.daten.art as Elementart]?.farbe ?? '#666';
  }

  protected person(f: ElementEntwurf): boolean {
    return f.art === 'rettling' || f.art === 'extern' || (f.art === 'sichtung' && !f.bezugId);
  }

  /** Sichtung bezieht sich auf einen Rettling, «Externe entfernen» auf eine externe Einsatzkraft. */
  protected bezuege(f: ElementEntwurf): UebungselementDto[] {
    const art = f.art === 'sichtung' ? 'rettling' : 'extern';
    return this.elemente().filter((e) => e.daten.art === art && e.id !== f.id);
  }

  protected async speichern(f: ElementEntwurf): Promise<void> {
    const p = { mandant: this.kontext.kennung(), id: this.planungId(), body: elementAnfrage(f) };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        f.id
          ? this.api.invoke(uebungselementAendern, { ...p, elementId: f.id })
          : this.api.invoke(uebungselementAnlegen, p),
      )
    ) {
      this.entwurf.set(null);
      this.liste.reload();
    }
  }

  /** Zweiter Klick löscht. */
  protected async loeschen(e: UebungselementDto): Promise<void> {
    if (this.nachfrage() !== e.id) {
      this.nachfrage.set(e.id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('planungen.geloescht', () =>
        this.api.invoke(uebungselementLoeschen, {
          mandant: this.kontext.kennung(),
          id: this.planungId(),
          elementId: e.id,
        }),
      )
    ) {
      this.liste.reload();
    }
  }
}
