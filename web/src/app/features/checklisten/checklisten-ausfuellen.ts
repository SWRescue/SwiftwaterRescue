import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { checklisteErledigen } from '../../core/api/generiert/fn/checklisten/checkliste-erledigen';
import { checklistenpunktSetzen } from '../../core/api/generiert/fn/checklisten/checklistenpunkt-setzen';
import { fahrzeugkontrolleErledigen } from '../../core/api/generiert/fn/checklisten/fahrzeugkontrolle-erledigen';
import { fahrzeugkontrolleMangelMelden } from '../../core/api/generiert/fn/checklisten/fahrzeugkontrolle-mangel-melden';
import { fahrzeugkontrolleMangelZurueckziehen } from '../../core/api/generiert/fn/checklisten/fahrzeugkontrolle-mangel-zurueckziehen';
import { fahrzeugkontrollePunktSetzen } from '../../core/api/generiert/fn/checklisten/fahrzeugkontrolle-punkt-setzen';
import { mangelMelden } from '../../core/api/generiert/fn/checklisten/mangel-melden';
import { mangelZurueckziehen } from '../../core/api/generiert/fn/checklisten/mangel-zurueckziehen';
import { ChecklistenlaufDto } from '../../core/api/generiert/models/checklistenlauf-dto';
import { LaufpunktDto } from '../../core/api/generiert/models/laufpunkt-dto';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Offener Mangel im Formular. */
interface MangelEntwurf {
  checklisteId: string;
  fahrzeugId: string | null;
  punktId: string;
  bemerkung: string;
  einsatzrelevant: boolean;
}

/** Anzahl erledigter Punkte: Haken gesetzt, Zahl oder Text ausgefüllt. */
export function fortschritt(l: ChecklistenlaufDto): { erledigt: number; gesamt: number } {
  return { erledigt: l.punkte.filter((p) => !!p.wert).length, gesamt: l.punkte.length };
}

/** Kennung einer Liste: Vorlage und bei Fahrzeuglisten das Fahrzeug. */
export function listenKey(l: ChecklistenlaufDto): string {
  return l.checklisteId + ':' + (l.fahrzeugId ?? '');
}

/**
 * Checklisten eines Einsatzes ausfüllen (CL-02, CL-04, CL-06): Werte speichern sofort, Mängel mit Bemerkung
 * und Einsatzrelevanz melden, Liste abschliessen oder wieder öffnen. Für das Einsatzfenster und «Meine
 * Checklisten» nach dem Einsatz; ohne Einsatz (leere Kennung) für periodische Fahrzeugkontrollen (CL-07).
 */
@Component({
  selector: 'sw-checklisten-ausfuellen',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung],
  template: `
    <div *transloco="let t" class="listen">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @for (l of listen(); track key(l)) {
        @let fertig = !!l.erledigt;
        @let f = fortschritt(l);
        <details [open]="listen().length === 1 || !fertig" data-test="checkliste">
          <summary>
            @if (l.fahrzeug) {
              <span class="chip" translate="no" data-test="fahrzeug">🚐 {{ l.fahrzeug }}</span>
            }
            <b translate="no">{{ l.name }}</b>
            <small>
              {{ f.erledigt }}/{{ f.gesamt }}
              @if (fertig) {
                · ✔ {{ t('checklisten.erledigt_von', { name: l.erledigtVon ?? '' }) }}
              }
            </small>
          </summary>
          @if (l.beschreibung) {
            <p class="hinweis" translate="no">{{ l.beschreibung }}</p>
          }
          <ul>
            @for (p of l.punkte; track p.id) {
              <li>
                @switch (p.art) {
                  @case ('haken') {
                    <label>
                      <input
                        type="checkbox"
                        [checked]="p.wert === '1'"
                        [disabled]="fertig || aktion.laeuft()"
                        (change)="setzen(l, p, $any($event.target).checked ? '1' : '')"
                      />
                      <span translate="no">{{ p.text }}</span>
                    </label>
                  }
                  @default {
                    <label class="feld">
                      <span translate="no">{{ p.text }}</span>
                      <input
                        [type]="p.art === 'zahl' ? 'number' : 'text'"
                        [attr.inputmode]="p.art === 'zahl' ? 'decimal' : null"
                        step="any"
                        maxlength="500"
                        [value]="p.wert ?? ''"
                        [disabled]="fertig || aktion.laeuft()"
                        (change)="setzen(l, p, $any($event.target).value)"
                      />
                    </label>
                  }
                }
                @for (m of p.maengel; track m.id) {
                  <p class="mangel" data-test="mangel">
                    ⚠ <span translate="no">{{ m.bemerkung }}</span>
                    @if (m.einsatzrelevant) {
                      <span class="chip">{{ t('checklisten.einsatzrelevant') }}</span>
                    }
                    <small translate="no">{{ m.von }}, {{ m.gemeldet | date: 'short' }}</small>
                    @if (m.zurueckziehbar && !fertig) {
                      <button type="button" (click)="zurueckziehen(m.id)">
                        {{ t('checklisten.zurueckziehen') }}
                      </button>
                    }
                  </p>
                }
                @if (!fertig) {
                  @if (mangel(); as e) {
                    @if (
                      e.checklisteId === l.checklisteId &&
                      e.fahrzeugId === (l.fahrzeugId ?? null) &&
                      e.punktId === p.id
                    ) {
                      <form (ngSubmit)="melden(e)" data-test="mangel-form">
                        <label class="feld">
                          {{ t('checklisten.bemerkung') }}
                          <input
                            name="bemerkung"
                            required
                            maxlength="500"
                            [(ngModel)]="e.bemerkung"
                          />
                        </label>
                        <label>
                          <input type="checkbox" name="relevant" [(ngModel)]="e.einsatzrelevant" />
                          {{ t('checklisten.einsatzrelevant') }}
                        </label>
                        <div class="knoepfe">
                          <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                            {{ t('checklisten.mangel_melden') }}
                          </button>
                          <button type="button" (click)="mangel.set(null)">
                            {{ t('allgemein.abbrechen') }}
                          </button>
                        </div>
                      </form>
                    }
                  }
                  <button
                    type="button"
                    class="klein"
                    data-test="mangel-neu"
                    (click)="mangelNeu(l, p)"
                  >
                    {{ t('checklisten.mangel') }}
                  </button>
                }
              </li>
            }
          </ul>
          <button
            type="button"
            [class.primaer]="!fertig"
            data-test="erledigt"
            [disabled]="aktion.laeuft()"
            (click)="erledigen(l, !fertig)"
          >
            {{ t(fertig ? 'checklisten.wieder_oeffnen' : 'checklisten.abschliessen') }}
          </button>
          @if (fertig) {
            <small>{{ l.erledigt | date: 'short' }}</small>
          }
        </details>
      } @empty {
        <p class="hinweis">{{ t('checklisten.keine_offenen') }}</p>
      }
    </div>
  `,
  styles: `
    ul {
      list-style: none;
      padding: 0;
      display: grid;
      gap: 0.4rem;
    }
    details {
      margin-bottom: 0.6rem;
    }
    summary small {
      margin-left: 0.4rem;
    }
    .mangel {
      margin: 0.2rem 0 0 1.4rem;
    }
    .klein {
      font-size: 0.8rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChecklistenAusfuellen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fortschritt = fortschritt;
  protected readonly key = listenKey;
  protected readonly mangel = signal<MangelEntwurf | null>(null);

  readonly einsatzId = input.required<string>();
  readonly listen = input.required<ChecklistenlaufDto[]>();
  /** Nach jeder Änderung; die Seite lädt die Listen neu. */
  readonly geaendert = output<void>();

  protected async setzen(l: ChecklistenlaufDto, p: LaufpunktDto, wert: string): Promise<void> {
    if ((p.wert ?? '') === wert) return;
    const mandant = this.kontext.kennung();
    const body = { wert: wert || null };
    await this.ausfuehren(() =>
      this.periodisch(l)
        ? this.api.invoke(fahrzeugkontrollePunktSetzen, {
            mandant,
            fahrzeugId: l.fahrzeugId!,
            checklisteId: l.checklisteId,
            punktId: p.id,
            body,
          })
        : this.api.invoke(checklistenpunktSetzen, {
            mandant,
            einsatzId: this.einsatzId(),
            checklisteId: l.checklisteId,
            punktId: p.id,
            fahrzeug: l.fahrzeugId ?? undefined,
            body,
          }),
    );
  }

  protected mangelNeu(l: ChecklistenlaufDto, p: LaufpunktDto): void {
    this.mangel.set({
      checklisteId: l.checklisteId,
      fahrzeugId: l.fahrzeugId ?? null,
      punktId: p.id,
      bemerkung: '',
      einsatzrelevant: false,
    });
  }

  protected async melden(e: MangelEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      punktId: e.punktId,
      bemerkung: e.bemerkung.trim(),
      einsatzrelevant: e.einsatzrelevant,
    };
    if (
      await this.ausfuehren(() =>
        !this.einsatzId() && e.fahrzeugId
          ? this.api.invoke(fahrzeugkontrolleMangelMelden, {
              mandant,
              fahrzeugId: e.fahrzeugId,
              checklisteId: e.checklisteId,
              body,
            })
          : this.api.invoke(mangelMelden, {
              mandant,
              einsatzId: this.einsatzId(),
              checklisteId: e.checklisteId,
              fahrzeug: e.fahrzeugId ?? undefined,
              body,
            }),
      )
    ) {
      this.mangel.set(null);
    }
  }

  protected zurueckziehen(id: string): Promise<boolean> {
    const mandant = this.kontext.kennung();
    return this.ausfuehren(() =>
      this.einsatzId()
        ? this.api.invoke(mangelZurueckziehen, { mandant, einsatzId: this.einsatzId(), id })
        : this.api.invoke(fahrzeugkontrolleMangelZurueckziehen, { mandant, id }),
    );
  }

  protected erledigen(l: ChecklistenlaufDto, erledigt: boolean): Promise<boolean> {
    const mandant = this.kontext.kennung();
    return this.ausfuehren(() =>
      this.periodisch(l)
        ? this.api.invoke(fahrzeugkontrolleErledigen, {
            mandant,
            fahrzeugId: l.fahrzeugId!,
            checklisteId: l.checklisteId,
            body: { erledigt },
          })
        : this.api.invoke(checklisteErledigen, {
            mandant,
            einsatzId: this.einsatzId(),
            checklisteId: l.checklisteId,
            fahrzeug: l.fahrzeugId ?? undefined,
            body: { erledigt },
          }),
    );
  }

  /** Periodische Kontrolle ohne Einsatz (CL-07). */
  private periodisch(l: ChecklistenlaufDto): boolean {
    return !this.einsatzId() && !!l.fahrzeugId;
  }

  private async ausfuehren(aufgabe: () => Promise<unknown>): Promise<boolean> {
    const ok = await this.aktion.ausfuehren(null, aufgabe);
    // Auch nach einem Fehler neu laden, damit die Felder wieder den gespeicherten Stand zeigen.
    this.geaendert.emit();
    return ok;
  }
}
