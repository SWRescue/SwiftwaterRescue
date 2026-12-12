import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { anonymisierbareEinsaetzeAbfragen } from '../../core/api/generiert/fn/einsatz/anonymisierbare-einsaetze-abfragen';
import { anonymisieren } from '../../core/api/generiert/fn/einsatz/anonymisieren';
import { anonymisierteAnzeigeAufheben } from '../../core/api/generiert/fn/einsatz/anonymisierte-anzeige-aufheben';
import { anonymisierungAbfragen } from '../../core/api/generiert/fn/einsatz/anonymisierung-abfragen';
import { anonymisierungSpeichern } from '../../core/api/generiert/fn/einsatz/anonymisierung-speichern';
import { AnonymisierungDto } from '../../core/api/generiert/models/anonymisierung-dto';
import { AnonymisierungsergebnisDto } from '../../core/api/generiert/models/anonymisierungsergebnis-dto';
import { AnonymisierungsstufeDto } from '../../core/api/generiert/models/anonymisierungsstufe-dto';
import { AnonymisierungstypDto } from '../../core/api/generiert/models/anonymisierungstyp-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { farbeOk } from '../lage/grundkarte';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { StatistikFilterFelder } from './statistik-filter';
import { Art, Zeitraum, grenzen } from './statistik-werte';

/** Wirksame Frist einer Stufe für einen Einsatztyp: eigene Frist, sonst die Vorgabe (LO-10). */
export function frist(
  stufe: AnonymisierungsstufeDto,
  typId: string,
  art: 'einsatz' | 'uebung',
): number | null {
  const eigen = stufe.fristen.find((f) => f.typId === typId);
  if (eigen) {
    const wert = art === 'einsatz' ? eigen.einsatz : eigen.uebung;
    return wert == null ? null : Number(wert);
  }
  return Number(art === 'einsatz' ? stufe.vorgabeEinsatz : stufe.vorgabeUebung);
}

/** Frist eines Typs setzen; die andere Art behält ihren wirksamen Wert. Leer = nie automatisch. */
export function fristSetzen(
  stufe: AnonymisierungsstufeDto,
  typId: string,
  art: 'einsatz' | 'uebung',
  wert: number | null,
): AnonymisierungsstufeDto {
  const eintrag = {
    typId,
    einsatz: art === 'einsatz' ? wert : frist(stufe, typId, 'einsatz'),
    uebung: art === 'uebung' ? wert : frist(stufe, typId, 'uebung'),
  };
  return { ...stufe, fristen: [...stufe.fristen.filter((f) => f.typId !== typId), eintrag] };
}

/** Eingabe einer Frist: leer oder ungültig = nie automatisch, sonst ganze Tage ab 0. */
export function tageLesen(text: unknown): number | null {
  const s = String(text ?? '').trim();
  const n = Number(s);
  return s === '' || !Number.isFinite(n) || n < 0 ? null : Math.round(n);
}

/** Anonymisierung (LO-03, LO-07 bis LO-11, LO-23); Recht «Anonymisieren». */
@Component({
  selector: 'sw-anonymisierung-verwaltung',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    DatePipe,
    FormsModule,
    Karte,
    Meldung,
    StatistikFilterFelder,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('anonymisierung.titel') }}</h2>
      <p class="hinweis">{{ t('anonymisierung.hinweis') }}</p>
      <div class="reiter" role="tablist">
        <button
          type="button"
          role="tab"
          [attr.aria-selected]="reiter() === 'einsaetze'"
          (click)="reiter.set('einsaetze')"
          data-test="reiter-einsaetze"
        >
          {{ t('anonymisierung.reiter_einsaetze') }}
        </button>
        <button
          type="button"
          role="tab"
          [attr.aria-selected]="reiter() === 'einstellung'"
          (click)="reiter.set('einstellung')"
          data-test="reiter-einstellung"
        >
          {{ t('anonymisierung.reiter_einstellung') }}
        </button>
      </div>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text, { n: ergebnis()?.angewendet ?? 0 })
        }}</sw-meldung>
      }
      @if (ergebnis()?.fehler?.length) {
        <sw-meldung data-test="ergebnis-fehler">
          {{ t('anonymisierung.fehler_einsaetze') }}
          <ul>
            @for (f of ergebnis()?.fehler; track f.einsatzId) {
              <li>
                <span translate="no">{{ meldungVon(f.einsatzId) }}</span>:
                {{ t('fehler.' + f.code) }}
              </li>
            }
          </ul>
        </sw-meldung>
      }
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }

      @if (reiter() === 'einstellung') {
        <sw-karte>
          <form swAenderungen (ngSubmit)="speichern()" data-test="anonymisierung-form">
            <p class="hinweis">{{ t('anonymisierung.fristen_hinweis') }}</p>
            @for (s of stufen(); track s.stufe; let i = $index) {
              <fieldset [attr.data-test]="'stufe-' + s.stufe">
                <legend>
                  <label>
                    <input
                      type="checkbox"
                      [checked]="s.angeboten"
                      (change)="angeboten(i, $any($event.target).checked)"
                      [attr.data-test]="'angeboten-' + s.stufe"
                    />
                    {{ t('anonymisierung.stufe_' + s.stufe) }}
                  </label>
                  @if (s.endgueltig) {
                    <span class="chip warnung">{{ t('anonymisierung.endgueltig') }}</span>
                  }
                </legend>
                <p class="hinweis">{{ t('anonymisierung.stufe_' + s.stufe + '_text') }}</p>
                @if (s.angeboten) {
                  <table class="liste">
                    <thead>
                      <tr>
                        <th>{{ t('anonymisierung.typ') }}</th>
                        <th>{{ t('anonymisierung.frist_einsatz') }}</th>
                        <th>{{ t('anonymisierung.frist_uebung') }}</th>
                      </tr>
                    </thead>
                    <tbody>
                      @for (ty of typen(); track ty.id) {
                        <tr>
                          <td translate="no">{{ ty.name }}</td>
                          @for (a of fristArten; track a) {
                            <td>
                              <input
                                type="number"
                                min="0"
                                class="tage"
                                [placeholder]="t('anonymisierung.nie')"
                                [ngModel]="fristVon(s, ty.id, a)"
                                (ngModelChange)="fristAendern(i, ty.id, a, $event)"
                                [name]="s.stufe + '-' + ty.id + '-' + a"
                                [attr.data-test]="'frist-' + s.stufe + '-' + a"
                              />
                            </td>
                          }
                        </tr>
                      }
                    </tbody>
                  </table>
                  <button type="button" (click)="vorgabe(i)" [disabled]="!s.fristen.length">
                    {{
                      t('anonymisierung.vorgabe', {
                        einsatz: s.vorgabeEinsatz,
                        uebung: s.vorgabeUebung,
                      })
                    }}
                  </button>
                }
              </fieldset>
            }
            <fieldset>
              <legend>{{ t('anonymisierung.sicherung') }}</legend>
              <p class="hinweis">{{ t('anonymisierung.sicherung_hinweis') }}</p>
              @for (ty of typen(); track ty.id; let i = $index) {
                <label>
                  <input
                    type="checkbox"
                    [checked]="ty.sicherung"
                    (change)="sicherung(i, $any($event.target).checked)"
                    data-test="sicherung"
                  />
                  <span translate="no">{{ ty.name }}</span>
                </label>
              }
            </fieldset>
            <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
              {{ t('allgemein.speichern') }}
            </button>
          </form>
        </sw-karte>
      } @else {
        <sw-statistik-filter
          [(zeitraum)]="zeitraum"
          [(art)]="art"
          [(typ)]="typ"
          [typen]="typen()"
        />
        @if (einsaetze.error(); as e) {
          <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
        }
        <sw-karte>
          <fieldset class="stufenwahl">
            <legend>{{ t('anonymisierung.stufen') }}</legend>
            @for (s of angeboteneStufen(); track s.stufe) {
              <label>
                <input
                  type="checkbox"
                  [checked]="gewaehlteStufen().has(s.stufe)"
                  (change)="stufeWaehlen(s.stufe, $any($event.target).checked)"
                  [attr.data-test]="'wahl-' + s.stufe"
                />
                {{ t('anonymisierung.stufe_' + s.stufe) }}
              </label>
            }
          </fieldset>
          @if (endgueltigGewaehlt()) {
            <label class="bestaetigung">
              <input
                type="checkbox"
                [checked]="bestaetigt()"
                (change)="bestaetigt.set($any($event.target).checked)"
                data-test="bestaetigt"
              />
              {{ t('anonymisierung.bestaetigen') }}
            </label>
          }
          <div class="knoepfe">
            <button
              class="haupt"
              type="button"
              (click)="anwenden()"
              [disabled]="!anwendbar()"
              data-test="anwenden"
            >
              {{ t('anonymisierung.anwenden', { n: auswahl().size }) }}
            </button>
            <button
              type="button"
              (click)="aufheben()"
              [disabled]="aktion.laeuft() || !auswahl().size"
              data-test="aufheben"
            >
              {{ t('anonymisierung.aufheben') }}
            </button>
          </div>
          <table class="liste" data-test="einsaetze">
            <thead>
              <tr>
                <th>
                  <input
                    type="checkbox"
                    [checked]="alleGewaehlt()"
                    (change)="alleWaehlen($any($event.target).checked)"
                    [attr.aria-label]="t('anonymisierung.alle')"
                    data-test="alle"
                  />
                </th>
                <th>{{ t('anonymisierung.alarmzeit') }}</th>
                <th>{{ t('anonymisierung.einsatz') }}</th>
                <th>{{ t('anonymisierung.stand') }}</th>
              </tr>
            </thead>
            <tbody>
              @for (e of einsaetze.value() ?? []; track e.id) {
                <tr>
                  <td>
                    <input
                      type="checkbox"
                      [checked]="auswahl().has(e.id)"
                      (change)="waehlen(e.id, $any($event.target).checked)"
                      data-test="einsatz-wahl"
                    />
                  </td>
                  <td>{{ e.alarmzeit | date: 'dd.MM.yyyy HH:mm' }}</td>
                  <td>
                    <span class="punkt" [style.background]="farbe(e.typfarbe)"></span>
                    <span translate="no">{{ e.typname }}</span>
                    @if (e.uebung) {
                      <span class="chip">{{ t('anonymisierung.uebung') }}</span>
                    }
                    <br />
                    <span translate="no">{{ e.meldung }}</span>
                  </td>
                  <td>
                    <details>
                      <summary data-test="einsatz-stand">
                        {{
                          t('anonymisierung.erledigt_anzahl', {
                            n: e.erledigt.length,
                            von: e.erledigt.length + e.offen.length,
                          })
                        }}
                      </summary>
                      @for (s of angeboteneStufen(); track s.stufe) {
                        @if (e.erledigt.includes(s.stufe) || e.offen.includes(s.stufe)) {
                          <label>
                            <input
                              type="checkbox"
                              [checked]="e.erledigt.includes(s.stufe)"
                              [disabled]="e.erledigt.includes(s.stufe) || aktion.laeuft()"
                              (change)="einzeln(e.id, s.stufe, s.endgueltig, $event)"
                              [attr.data-test]="'einzeln-' + s.stufe"
                            />
                            {{ t('anonymisierung.stufe_' + s.stufe) }}
                          </label>
                        }
                      }
                    </details>
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td colspan="4">{{ t('anonymisierung.keine') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </sw-karte>
      }
    </section>
  `,
  styles: `
    .reiter {
      display: flex;
      gap: 0.5rem;
      margin-bottom: 1rem;
    }
    .reiter [aria-selected='true'] {
      font-weight: bold;
      text-decoration: underline;
    }
    fieldset {
      display: flex;
      flex-direction: column;
      gap: 0.4rem;
      margin-bottom: 1rem;
    }
    legend {
      display: flex;
      gap: 0.5rem;
      align-items: center;
    }
    .stufenwahl {
      flex-direction: row;
      flex-wrap: wrap;
      gap: 0.4rem 1rem;
    }
    .tage {
      width: 6rem;
    }
    .knoepfe {
      display: flex;
      gap: 0.5rem;
      margin-bottom: 1rem;
    }
    .bestaetigung {
      display: block;
      margin-bottom: 0.5rem;
    }
    .punkt {
      display: inline-block;
      width: 0.7rem;
      height: 0.7rem;
      border-radius: 50%;
      margin-right: 0.3rem;
    }
    .chip {
      margin-left: 0.3rem;
    }
    details label {
      display: block;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AnonymisierungVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly farbe = (f: string) => farbeOk(f);
  protected readonly fristArten = ['einsatz', 'uebung'] as const;

  protected readonly reiter = signal<'einsaetze' | 'einstellung'>('einsaetze');
  protected readonly stufen = signal<AnonymisierungsstufeDto[]>([]);
  protected readonly typen = signal<AnonymisierungstypDto[]>([]);
  protected readonly zeitraum = signal<Zeitraum>({ art: 'gesamt' });
  protected readonly art = signal<Art>('alle');
  protected readonly typ = signal('');
  protected readonly auswahl = signal<ReadonlySet<string>>(new Set());
  protected readonly gewaehlteStufen = signal<ReadonlySet<string>>(new Set(['anzeige']));
  protected readonly bestaetigt = signal(false);
  protected readonly ergebnis = signal<AnonymisierungsergebnisDto | null>(null);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(anonymisierungAbfragen, { mandant }),
  });

  protected readonly einsaetze = resource({
    params: () => {
      const mandant = this.kontext.kennung();
      if (!mandant || this.reiter() !== 'einsaetze') {
        return undefined;
      }
      const typ = this.typ();
      return {
        mandant,
        ...grenzen(this.zeitraum()),
        art: this.art(),
        typ: typ ? [typ] : undefined,
      };
    },
    loader: ({ params }) => this.api.invoke(anonymisierbareEinsaetzeAbfragen, params),
  });

  /** Gespeicherte Stufen: nur angebotene lassen sich anwenden. */
  protected readonly angeboteneStufen = computed(
    () => this.daten.value()?.stufen.filter((s) => s.angeboten) ?? [],
  );
  protected readonly endgueltigGewaehlt = computed(() =>
    this.angeboteneStufen().some((s) => s.endgueltig && this.gewaehlteStufen().has(s.stufe)),
  );
  protected readonly anwendbar = computed(
    () =>
      !this.aktion.laeuft() &&
      this.auswahl().size > 0 &&
      this.gewaehlteStufen().size > 0 &&
      (!this.endgueltigGewaehlt() || this.bestaetigt()),
  );
  protected readonly alleGewaehlt = computed(() => {
    const liste = this.einsaetze.value() ?? [];
    return liste.length > 0 && liste.every((e) => this.auswahl().has(e.id));
  });

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.uebernehmen(d);
      }
    });
    // Eine neue Liste setzt die Auswahl zurück, damit nie Unsichtbares anonymisiert wird.
    effect(() => {
      this.einsaetze.value();
      this.auswahl.set(new Set());
    });
  }

  private uebernehmen(d: AnonymisierungDto): void {
    this.stufen.set(d.stufen.map((s) => ({ ...s, fristen: [...s.fristen] })));
    this.typen.set(d.typen.filter((t) => t.aktiv).map((t) => ({ ...t })));
  }

  protected fristVon(s: AnonymisierungsstufeDto, typId: string, a: 'einsatz' | 'uebung') {
    return frist(s, typId, a);
  }

  protected fristAendern(i: number, typId: string, a: 'einsatz' | 'uebung', wert: unknown): void {
    this.stufen.update((l) =>
      l.map((s, j) => (j === i ? fristSetzen(s, typId, a, tageLesen(wert)) : s)),
    );
  }

  protected angeboten(i: number, an: boolean): void {
    this.stufen.update((l) => l.map((s, j) => (j === i ? { ...s, angeboten: an } : s)));
  }

  protected vorgabe(i: number): void {
    this.stufen.update((l) => l.map((s, j) => (j === i ? { ...s, fristen: [] } : s)));
  }

  protected sicherung(i: number, an: boolean): void {
    this.typen.update((l) => l.map((t, j) => (j === i ? { ...t, sicherung: an } : t)));
  }

  protected async speichern(): Promise<void> {
    this.ergebnis.set(null);
    const body = {
      stufen: this.stufen().map((s) => ({
        stufe: s.stufe,
        angeboten: s.angeboten,
        fristen: s.fristen,
      })),
      ohneSicherung: this.typen()
        .filter((t) => !t.sicherung)
        .map((t) => t.id),
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(anonymisierungSpeichern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected waehlen(id: string, an: boolean): void {
    this.auswahl.update((s) => {
      const neu = new Set(s);
      if (an) {
        neu.add(id);
      } else {
        neu.delete(id);
      }
      return neu;
    });
  }

  protected alleWaehlen(an: boolean): void {
    this.auswahl.set(new Set(an ? (this.einsaetze.value() ?? []).map((e) => e.id) : []));
  }

  protected stufeWaehlen(stufe: string, an: boolean): void {
    this.bestaetigt.set(false);
    this.gewaehlteStufen.update((s) => {
      const neu = new Set(s);
      if (an) {
        neu.add(stufe);
      } else {
        neu.delete(stufe);
      }
      return neu;
    });
  }

  protected meldungVon(id: string): string {
    return this.einsaetze.value()?.find((e) => e.id === id)?.meldung ?? id;
  }

  protected anwenden(): Promise<void> {
    return this.ausfuehren([...this.auswahl()], [...this.gewaehlteStufen()]);
  }

  /** Eine Stufe für einen Einsatz; endgültige nur nach Bestätigung im Auswahlbereich. */
  protected async einzeln(
    id: string,
    stufe: string,
    endgueltig: boolean,
    ev: Event,
  ): Promise<void> {
    const feld = ev.target as HTMLInputElement;
    if (endgueltig && !(this.bestaetigt() && this.gewaehlteStufen().has(stufe))) {
      feld.checked = false;
      this.ergebnis.set(null);
      this.aktion.meldung.set({ text: 'anonymisierung.erst_bestaetigen', fehler: true });
      return;
    }
    await this.ausfuehren([id], [stufe]);
  }

  private async ausfuehren(einsaetze: string[], stufen: string[]): Promise<void> {
    this.ergebnis.set(null);
    const ok = await this.aktion.ausfuehren(null, async () => {
      const r = await this.api.invoke(anonymisieren, {
        mandant: this.kontext.kennung(),
        body: { einsaetze, stufen },
      });
      this.ergebnis.set(r);
      this.aktion.meldung.set({ text: 'anonymisierung.angewendet', fehler: false });
    });
    if (ok) {
      this.bestaetigt.set(false);
      this.einsaetze.reload();
    }
  }

  protected async aufheben(): Promise<void> {
    this.ergebnis.set(null);
    const einsaetze = [...this.auswahl()];
    const ok = await this.aktion.ausfuehren('anonymisierung.aufgehoben', () =>
      this.api.invoke(anonymisierteAnzeigeAufheben, {
        mandant: this.kontext.kennung(),
        body: { einsaetze },
      }),
    );
    if (ok) {
      this.einsaetze.reload();
    }
  }
}
