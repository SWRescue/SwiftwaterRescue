import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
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
import { assistentTesten } from '../../core/api/generiert/fn/assistent-verwaltung/assistent-testen';
import { assistentVerbrauchAbfragen } from '../../core/api/generiert/fn/assistent-verwaltung/assistent-verbrauch-abfragen';
import { assistentVerwaltungAbfragen } from '../../core/api/generiert/fn/assistent-verwaltung/assistent-verwaltung-abfragen';
import { assistentVerwaltungSpeichern } from '../../core/api/generiert/fn/assistent-verwaltung/assistent-verwaltung-speichern';
import type {
  AssistentdatenschutzDto,
  AssistentfreigabeDto,
  Assistentmodus,
  AssistenttestDto,
  AssistentVerwaltungDto,
} from '../../core/api/generiert/models';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { FUNKTIONEN, MODI, VERWALTUNG } from './assistent';

/** Formular der Anbietereinstellungen. */
interface Formular {
  aktiv: boolean;
  anbieter: string;
  basisUrl: string;
  modell: string;
  schluessel: string;
  wartezeitS: number;
  antwortlaenge: number;
  proTag: number;
  proPersonTag: number;
}

/** Schlüssel einer Freigabe in der Matrix. */
export const freigabeSchluessel = (bereich: string, rolle: string, funktion: string): string =>
  `${bereich}|${rolle}|${funktion}`;

/** Freigaben als Matrix; «Aus» wird nicht gespeichert. */
export function alsMatrix(
  freigaben: readonly AssistentfreigabeDto[],
): Record<string, Assistentmodus> {
  const m: Record<string, Assistentmodus> = {};
  for (const f of freigaben) {
    m[freigabeSchluessel(f.bereich, f.rolle, f.funktion)] = f.modus;
  }
  return m;
}

export function alsFreigaben(matrix: Record<string, Assistentmodus>): AssistentfreigabeDto[] {
  return Object.entries(matrix)
    .filter(([, modus]) => modus !== 'Aus')
    .map(([schluessel, modus]) => {
      const [bereich, rolle, funktion] = schluessel.split('|');
      return { bereich, rolle, funktion, modus };
    });
}

/**
 * Verwaltung «AI-Assistent» (Recht «cfg_ai»): Anbieter und Grenzen (AI-01, AI-06), Freigaben je Bereich, Rolle und
 * Funktion (AI-04), Datenschutz je Einsatztyp (AI-05), Verbindungstest und Verbrauch (AI-06).
 */
@Component({
  selector: 'sw-assistent-verwaltung',
  imports: [Zahlbereich, TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('assistent.titel') }}</h2>
      <p class="hinweis">{{ t('assistent.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (daten.value(); as d) {
        <sw-karte>
          <h3>{{ t('assistent.anbieter') }}</h3>
          <label class="haken">
            <input type="checkbox" name="aktiv" [(ngModel)]="form.aktiv" data-test="aktiv" />
            {{ t('assistent.aktiv') }}
          </label>
          <label class="feld">
            {{ t('assistent.anbieter') }}
            <select name="anbieter" [(ngModel)]="form.anbieter" data-test="anbieter">
              <option value="openai">{{ t('assistent.anbieter_openai') }}</option>
              <option value="anthropic">Anthropic</option>
            </select>
          </label>
          <label class="feld">
            {{ t('assistent.url') }}
            <input
              name="url"
              [(ngModel)]="form.basisUrl"
              [placeholder]="
                form.anbieter === 'anthropic' ? 'https://api.anthropic.com' : 'https://…/v1'
              "
              data-test="url"
            />
          </label>
          <p class="hinweis">{{ t('assistent.url_hinweis') }}</p>
          <label class="feld">
            {{ t('assistent.modell') }}
            <input
              name="modell"
              [(ngModel)]="form.modell"
              [placeholder]="
                form.anbieter === 'anthropic' ? 'claude-opus-5-5' : 'mistral-large-latest'
              "
              data-test="modell"
            />
          </label>
          <label class="feld">
            {{ t('assistent.schluessel') }}
            <input
              name="schluessel"
              type="password"
              autocomplete="off"
              [(ngModel)]="form.schluessel"
              [placeholder]="
                d.einstellungen.schluesselGesetzt ? t('assistent.schluessel_gesetzt') : ''
              "
              data-test="schluessel"
            />
          </label>
          <p class="hinweis">{{ t('assistent.schluessel_hinweis') }}</p>
          <div class="reihe">
            <label class="feld">
              {{ t('assistent.wartezeit') }}
              <input
                name="wartezeit"
                type="number"
                min="5"
                max="180"
                [(ngModel)]="form.wartezeitS"
              />
            </label>
            <label class="feld">
              {{ t('assistent.antwortlaenge') }}
              <input
                name="laenge"
                type="number"
                min="100"
                max="8000"
                [(ngModel)]="form.antwortlaenge"
              />
            </label>
            <label class="feld">
              {{ t('assistent.pro_tag') }}
              <input name="tag" type="number" min="0" [(ngModel)]="form.proTag" />
            </label>
            <label class="feld">
              {{ t('assistent.pro_person') }}
              <input name="person" type="number" min="0" [(ngModel)]="form.proPersonTag" />
            </label>
          </div>
          <p class="hinweis">{{ t('assistent.grenzen_hinweis') }}</p>
          <div class="knoepfe">
            <button
              type="button"
              [disabled]="aktion.laeuft()"
              (click)="speichern()"
              data-test="speichern"
            >
              {{ t('allgemein.speichern') }}
            </button>
            <button
              type="button"
              [disabled]="aktion.laeuft()"
              (click)="testen()"
              data-test="testen"
            >
              {{ t('assistent.testen') }}
            </button>
          </div>
          @if (test(); as r) {
            <sw-meldung [art]="r.ok ? 'erfolg' : 'fehler'" data-test="test">
              {{
                r.ok
                  ? t('assistent.test_ok', { ms: r.millisekunden })
                  : t('fehler.' + (r.fehler ?? 'assistent.fehler'))
              }}
            </sw-meldung>
          }
        </sw-karte>

        <sw-karte>
          <h3>{{ t('assistent.freigaben') }}</h3>
          <p class="hinweis">{{ t('assistent.freigaben_hinweis') }}</p>
          @if (d.standard) {
            <p class="hinweis" data-test="standard">{{ t('assistent.standard') }}</p>
          }
          <label class="feld">
            {{ t('assistent.bereich') }}
            <select name="bereich" [(ngModel)]="bereich" data-test="bereich">
              <option [value]="verwaltung">{{ t('assistent.bereich_verwaltung') }}</option>
              @for (ty of d.typen; track ty.id) {
                <option [value]="ty.id" translate="no">{{ ty.name }}</option>
              }
            </select>
          </label>
          <div class="breit">
            <table class="liste" data-test="matrix">
              <thead>
                <tr>
                  <th>{{ t('assistent.rolle') }}</th>
                  @for (f of funktionen; track f) {
                    <th>{{ t('assistent.funktion.' + f) }}</th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (r of rollen(); track r.id) {
                  <tr>
                    <td translate="no">
                      {{ r.name }}
                      @if (r.spezialrolle) {
                        <small>({{ t('assistent.spezialrolle') }})</small>
                      }
                    </td>
                    @for (f of funktionen; track f) {
                      <td>
                        <select
                          [ngModel]="modus(r.id, f)"
                          (ngModelChange)="setzen(r.id, f, $event)"
                          [attr.aria-label]="r.name + ' – ' + t('assistent.funktion.' + f)"
                          [attr.data-test]="'modus-' + f"
                        >
                          @for (m of modi; track m) {
                            @if (m !== 'Begleitend' || f !== 'chat') {
                              <option [value]="m">{{ t('assistent.modus.' + m) }}</option>
                            }
                          }
                        </select>
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </sw-karte>

        <sw-karte>
          <h3>{{ t('assistent.datenschutz') }}</h3>
          <p class="hinweis">{{ t('assistent.datenschutz_hinweis') }}</p>
          <table class="liste" data-test="datenschutz">
            <thead>
              <tr>
                <th>{{ t('assistent.einsatztyp') }}</th>
                <th>{{ t('assistent.namen_ersetzen') }}</th>
                <th>{{ t('assistent.koordinaten_runden') }}</th>
              </tr>
            </thead>
            <tbody>
              @for (s of schutz(); track s.einsatztypId) {
                <tr>
                  <td translate="no">{{ typname(s.einsatztypId) }}</td>
                  <td>
                    <input
                      type="checkbox"
                      [checked]="s.namenErsetzen"
                      (change)="schutzSetzen(s.einsatztypId, 'namenErsetzen', $event)"
                      [attr.aria-label]="t('assistent.namen_ersetzen')"
                    />
                  </td>
                  <td>
                    <input
                      type="checkbox"
                      [checked]="s.koordinatenRunden"
                      (change)="schutzSetzen(s.einsatztypId, 'koordinatenRunden', $event)"
                      [attr.aria-label]="t('assistent.koordinaten_runden')"
                    />
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <p class="hinweis">{{ t('assistent.rettlinge_hinweis') }}</p>
          <div class="knoepfe">
            <button type="button" [disabled]="aktion.laeuft()" (click)="speichern()">
              {{ t('allgemein.speichern') }}
            </button>
          </div>
        </sw-karte>
      }

      <sw-karte>
        <h3>{{ t('assistent.verbrauch') }}</h3>
        @if (verbrauch.value(); as v) {
          <p data-test="verbrauch-heute">
            {{ t('assistent.heute', { anzahl: v.heute, max: v.proTag || '∞' }) }}
          </p>
          @if (v.funktionen.length) {
            <table class="liste">
              <thead>
                <tr>
                  <th>{{ t('assistent.funktion_spalte') }}</th>
                  <th>{{ t('assistent.spalte_heute') }}</th>
                  <th>{{ t('assistent.spalte_30') }}</th>
                  <th>{{ t('assistent.spalte_fehler') }}</th>
                  <th>{{ t('assistent.spalte_tokens') }}</th>
                </tr>
              </thead>
              <tbody>
                @for (z of v.funktionen; track z.funktion) {
                  <tr>
                    <td>{{ t('assistent.funktion.' + z.funktion) }}</td>
                    <td>{{ z.heute }}</td>
                    <td>{{ z.tage30 }}</td>
                    <td>{{ z.fehlgeschlagen30 }}</td>
                    <td>{{ z.tokens30 }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
          @if (v.personen.length) {
            <table class="liste">
              <thead>
                <tr>
                  <th>{{ t('assistent.person') }}</th>
                  <th>{{ t('assistent.spalte_heute') }}</th>
                  <th>{{ t('assistent.spalte_30') }}</th>
                </tr>
              </thead>
              <tbody>
                @for (p of v.personen; track p.name) {
                  <tr>
                    <td translate="no">{{ p.name }}</td>
                    <td>{{ p.heute }}</td>
                    <td>{{ p.tage30 }}</td>
                  </tr>
                }
              </tbody>
            </table>
          }
        }
      </sw-karte>
    </section>
  `,
  styles: `
    .reihe,
    .knoepfe {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
      margin-top: 0.5rem;
    }
    .reihe input {
      width: 7rem;
    }
    .breit {
      overflow-x: auto;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistentVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly funktionen = FUNKTIONEN;
  protected readonly modi = MODI;
  protected readonly verwaltung = VERWALTUNG;

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(assistentVerwaltungAbfragen, { mandant }),
  });
  protected readonly verbrauch = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(assistentVerbrauchAbfragen, { mandant }),
  });

  protected form: Formular = {
    aktiv: false,
    anbieter: 'openai',
    basisUrl: '',
    modell: '',
    schluessel: '',
    wartezeitS: 60,
    antwortlaenge: 2000,
    proTag: 0,
    proPersonTag: 0,
  };
  protected readonly bereich = signal(VERWALTUNG);
  private readonly matrix = signal<Record<string, Assistentmodus>>({});
  protected readonly schutz = signal<AssistentdatenschutzDto[]>([]);
  protected readonly test = signal<AssistenttestDto | null>(null);

  /** In der Verwaltung gibt es keine Spezialrollen (nur im Einsatz). */
  protected readonly rollen = computed(() =>
    (this.daten.value()?.rollen ?? []).filter(
      (r) => !r.spezialrolle || this.bereich() !== VERWALTUNG,
    ),
  );

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.uebernehmen(d);
      }
    });
  }

  private uebernehmen(d: AssistentVerwaltungDto): void {
    const e = d.einstellungen;
    this.form = {
      aktiv: e.aktiv,
      anbieter: e.anbieter,
      basisUrl: e.basisUrl,
      modell: e.modell,
      schluessel: '',
      wartezeitS: Number(e.wartezeitS),
      antwortlaenge: Number(e.antwortlaenge),
      proTag: Number(e.proTag),
      proPersonTag: Number(e.proPersonTag),
    };
    this.matrix.set(alsMatrix(d.freigaben));
    // Typen ohne Eintrag: Standard (ersetzen und runden).
    this.schutz.set(
      d.typen.map(
        (ty) =>
          d.datenschutz.find((s) => s.einsatztypId === ty.id) ?? {
            einsatztypId: ty.id,
            namenErsetzen: true,
            koordinatenRunden: true,
          },
      ),
    );
  }

  protected modus(rolle: string, funktion: string): Assistentmodus {
    return this.matrix()[freigabeSchluessel(this.bereich(), rolle, funktion)] ?? 'Aus';
  }

  protected setzen(rolle: string, funktion: string, modus: Assistentmodus): void {
    this.matrix.update((m) => ({
      ...m,
      [freigabeSchluessel(this.bereich(), rolle, funktion)]: modus,
    }));
  }

  protected typname(id: string): string {
    return this.daten.value()?.typen.find((ty) => ty.id === id)?.name ?? '';
  }

  protected schutzSetzen(
    id: string,
    feld: 'namenErsetzen' | 'koordinatenRunden',
    ereignis: Event,
  ): void {
    const wert = (ereignis.target as HTMLInputElement).checked;
    this.schutz.update((liste) =>
      liste.map((s) => (s.einsatztypId === id ? { ...s, [feld]: wert } : s)),
    );
  }

  protected async speichern(): Promise<void> {
    const mandant = this.kontext.kennung();
    const f = this.form;
    const ok = await this.aktion.ausfuehren('assistent.gespeichert', () =>
      this.api.invoke(assistentVerwaltungSpeichern, {
        mandant,
        body: {
          aktiv: f.aktiv,
          anbieter: f.anbieter,
          basisUrl: f.basisUrl.trim() || null,
          modell: f.modell.trim() || null,
          schluessel: f.schluessel.trim() || null,
          wartezeitS: Number(f.wartezeitS),
          antwortlaenge: Number(f.antwortlaenge),
          proTag: Number(f.proTag),
          proPersonTag: Number(f.proPersonTag),
          freigaben: alsFreigaben(this.matrix()),
          datenschutz: this.schutz(),
        },
      }),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected async testen(): Promise<void> {
    this.test.set(null);
    await this.aktion.ausfuehren(null, async () => {
      this.test.set(await this.api.invoke(assistentTesten, { mandant: this.kontext.kennung() }));
    });
    this.verbrauch.reload();
  }
}
