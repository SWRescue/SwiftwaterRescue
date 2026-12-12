import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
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
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { erreichbarkeitAbfragen } from '../../core/api/generiert/fn/kommunikation/erreichbarkeit-abfragen';
import { erreichbarkeitseinstellungenAendern } from '../../core/api/generiert/fn/kommunikation/erreichbarkeitseinstellungen-aendern';
import { probealarmAusloesen } from '../../core/api/generiert/fn/kommunikation/probealarm-ausloesen';
import { stillerTestSenden } from '../../core/api/generiert/fn/kommunikation/stiller-test-senden';
import { ErreichbarkeitseinstellungenDto } from '../../core/api/generiert/models/erreichbarkeitseinstellungen-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { ALARMSTUFEN } from '../einsatzkonfiguration/konfiguration';
import { umschalten } from '../lage-verwaltung/lage-einstellungen';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** «07:30» aus Minuten nach Mitternacht. */
export function uhrzeitText(minuten: number): string {
  const h = Math.floor(minuten / 60);
  const m = minuten % 60;
  return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
}

/** Minuten nach Mitternacht aus «07:30»; 0 bei ungültiger Eingabe. */
export function uhrzeitMinuten(text: string): number {
  const t = /^(\d{1,2}):(\d{2})$/.exec(text.trim());
  if (!t) return 0;
  return Math.min(23, Number(t[1])) * 60 + Math.min(59, Number(t[2]));
}

const RANG: Record<string, number> = { rot: 0, keine: 1, gelb: 2, gruen: 3 };

/**
 * Verwaltung «Erreichbarkeit» mit dem Recht «Erreichbarkeit prüfen»: Ampel je Person und Gerät mit Gründen
 * (ER-02, ER-04), stiller Test und Probealarm (ER-03, ER-05).
 */
@Component({
  selector: 'sw-erreichbarkeit',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('erreichbarkeit.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text, { anzahl: versendet() })
        }}</sw-meldung>
      }
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      @if (daten.value(); as d) {
        <sw-karte [titel]="t('erreichbarkeit.personen')">
          <p class="zusammenfassung">
            @for (s of stufenListe; track s) {
              <span class="punkt" [class]="s"></span> {{ zaehler()[s] ?? 0 }}
            }
          </p>
          <table class="tabelle" data-test="personen">
            <tbody>
              @for (p of personen(); track p.kontoId) {
                <tr>
                  <td>
                    <span
                      class="punkt"
                      [class]="p.stufe"
                      [title]="t('erreichbarkeit.stufe.' + p.stufe)"
                    ></span>
                  </td>
                  <td translate="no">{{ p.name }}</td>
                  <td>
                    @for (g of p.geraete; track g.geraet) {
                      <div class="geraet">
                        <span class="punkt" [class]="g.stufe"></span>
                        <span translate="no">{{ g.modell || g.plattform }} · {{ g.version }}</span>
                        <small> · {{ g.gemeldet | date: 'short' }}</small>
                        @for (r of g.gruende; track r) {
                          <span class="grund">{{ t('erreichbarkeit.grund.' + r) }}</span>
                        }
                      </div>
                    } @empty {
                      <small class="hinweis">{{ t('erreichbarkeit.keine_app') }}</small>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td class="hinweis">{{ t('erreichbarkeit.leer') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </sw-karte>

        @if (form(); as f) {
          <sw-karte [titel]="t('erreichbarkeit.einstellungen')">
            <form swAenderungen (ngSubmit)="speichern(f)" data-test="erreichbarkeit-form">
              <label class="feld zeile">
                <input name="still" type="checkbox" [(ngModel)]="f.stillerTest" />
                {{ t('erreichbarkeit.stiller_test') }}
              </label>
              <label class="feld">
                {{ t('erreichbarkeit.test_tage') }}
                <input name="tage" type="number" min="1" max="60" [(ngModel)]="f.testTage" />
              </label>
              <p class="hinweis">
                {{ t('erreichbarkeit.letzter_test') }}:
                {{ d.letzterTest ? (d.letzterTest | date: 'short') : '–' }}
              </p>
              <label class="feld">
                {{ t('erreichbarkeit.mindestversion') }}
                <input name="minv" [(ngModel)]="f.mindestversion" placeholder="1.4.0" />
              </label>
              <h3>{{ t('erreichbarkeit.probealarm') }}</h3>
              <label class="feld zeile">
                <input name="probe" type="checkbox" [(ngModel)]="f.probealarm" />
                {{ t('erreichbarkeit.probealarm_an') }}
              </label>
              <label class="feld">
                {{ t('erreichbarkeit.rhythmus') }}
                <select name="rhy" [(ngModel)]="f.rhythmus">
                  @for (r of rhythmen; track r) {
                    <option [value]="r">{{ t('erreichbarkeit.rhythmus_' + r) }}</option>
                  }
                </select>
              </label>
              @if (f.rhythmus === 'monat') {
                <label class="feld">
                  {{ t('erreichbarkeit.monatswoche') }}
                  <select name="mw" [(ngModel)]="f.monatsWoche">
                    @for (w of [1, 2, 3, 4, 5]; track w) {
                      <option [ngValue]="w">{{ t('erreichbarkeit.woche_' + w) }}</option>
                    }
                  </select>
                </label>
              }
              <label class="feld">
                {{ t('erreichbarkeit.wochentag') }}
                <select name="wt" [(ngModel)]="f.wochentag">
                  @for (w of [1, 2, 3, 4, 5, 6, 0]; track w) {
                    <option [ngValue]="w">{{ t('erreichbarkeit.tag_' + w) }}</option>
                  }
                </select>
              </label>
              <label class="feld">
                {{ t('erreichbarkeit.uhrzeit') }}
                <input name="uhr" type="time" [(ngModel)]="uhrzeit" />
              </label>
              <label class="feld">
                {{ t('erreichbarkeit.stufe_titel') }}
                <select name="stufe" [(ngModel)]="f.stufe">
                  @for (s of stufen; track s) {
                    <option [value]="s">{{ t('alarmstufe.' + s) }}</option>
                  }
                </select>
              </label>
              <fieldset>
                <legend>{{ t('erreichbarkeit.gruppen') }}</legend>
                @for (g of gruppen(); track g.id) {
                  <label class="zeile">
                    <input
                      type="checkbox"
                      [checked]="f.gruppen.includes(g.id)"
                      (change)="f.gruppen = umschalten(f.gruppen, g.id, !f.gruppen.includes(g.id))"
                    />
                    <span translate="no">{{ g.name }}</span>
                  </label>
                }
                <small class="hinweis">{{ t('erreichbarkeit.gruppen_hinweis') }}</small>
              </fieldset>
              @if (d.naechsterProbealarm) {
                <p class="hinweis" data-test="naechster">
                  {{
                    t('erreichbarkeit.naechster', {
                      zeit: (d.naechsterProbealarm | date: 'EEEE, short'),
                    })
                  }}
                </p>
              }
              <div class="zeile">
                <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                  {{ t('allgemein.speichern') }}
                </button>
                <button
                  type="button"
                  data-test="test"
                  [disabled]="aktion.laeuft()"
                  (click)="test()"
                >
                  {{ t('erreichbarkeit.test_jetzt') }}
                </button>
                <button
                  type="button"
                  data-test="probe"
                  [disabled]="aktion.laeuft()"
                  (click)="probe()"
                >
                  {{ t('erreichbarkeit.probe_jetzt') }}
                </button>
              </div>
            </form>
          </sw-karte>
        }
      }
    </section>
  `,
  styles: `
    .punkt {
      display: inline-block;
      width: 0.8rem;
      height: 0.8rem;
      border-radius: 50%;
      background: #9e9e9e;
      vertical-align: middle;
      margin: 0 0.2rem;
    }
    .punkt.gruen {
      background: #2e7d32;
    }
    .punkt.gelb {
      background: #f9a825;
    }
    .punkt.rot {
      background: #c62828;
    }
    .geraet {
      margin: 0.15rem 0;
    }
    .grund {
      display: inline-block;
      margin-left: 0.3rem;
      padding: 0 0.3rem;
      border-radius: 0.3rem;
      background: rgba(0, 0, 0, 0.08);
      font-size: 0.8rem;
    }
    h3 {
      margin: 1rem 0 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Erreichbarkeit {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly umschalten = umschalten;
  protected readonly stufen = ALARMSTUFEN;
  protected readonly rhythmen = ['woche', 'zweiwochen', 'vierwochen', 'monat'];
  protected readonly stufenListe = ['gruen', 'gelb', 'rot', 'keine'];
  protected readonly fehler = fehlerSchluessel;

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(erreichbarkeitAbfragen, { mandant }),
  });
  protected readonly form = signal<ErreichbarkeitseinstellungenDto | null>(null);
  protected uhrzeit = '19:00';
  protected readonly versendet = signal(0);

  protected readonly personen = computed(() =>
    [...(this.daten.value()?.personen ?? [])].sort(
      (a, b) => (RANG[a.stufe] ?? 9) - (RANG[b.stufe] ?? 9) || a.name.localeCompare(b.name),
    ),
  );
  protected readonly zaehler = computed(() => {
    const z: Record<string, number> = {};
    for (const p of this.daten.value()?.personen ?? []) z[p.stufe] = (z[p.stufe] ?? 0) + 1;
    return z;
  });
  protected readonly gruppen = computed(() =>
    (this.kontext.gruppen.value() ?? []).filter((g) => g.aktiv),
  );

  constructor() {
    effect(() => {
      const e = this.daten.value()?.einstellungen;
      if (e) {
        this.form.set({ ...e, gruppen: [...e.gruppen] });
        this.uhrzeit = uhrzeitText(Number(e.uhrzeit));
      }
    });
  }

  protected async speichern(f: ErreichbarkeitseinstellungenDto): Promise<void> {
    const body: ErreichbarkeitseinstellungenDto = {
      ...f,
      mindestversion: leer(f.mindestversion),
      testTage: Number(f.testTage),
      wochentag: Number(f.wochentag),
      monatsWoche: Number(f.monatsWoche),
      uhrzeit: uhrzeitMinuten(this.uhrzeit),
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(erreichbarkeitseinstellungenAendern, {
          mandant: this.kontext.kennung(),
          body,
        }),
      )
    ) {
      this.daten.reload();
    }
  }

  protected async test(): Promise<void> {
    await this.aktion.ausfuehren('erreichbarkeit.test_gesendet', async () => {
      const r = await this.api.invoke(stillerTestSenden, { mandant: this.kontext.kennung() });
      this.versendet.set(Number(r.empfaenger));
    });
    this.daten.reload();
  }

  protected async probe(): Promise<void> {
    await this.aktion.ausfuehren('erreichbarkeit.probe_gesendet', async () => {
      const r = await this.api.invoke(probealarmAusloesen, { mandant: this.kontext.kennung() });
      this.versendet.set(Number(r.empfaenger));
    });
  }
}
