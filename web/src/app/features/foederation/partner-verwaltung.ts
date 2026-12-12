import { ChangeDetectionStrategy, Component, inject, resource, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { partnerAbfragen } from '../../core/api/generiert/fn/partnerorganisationen/partner-abfragen';
import { partnerAendern } from '../../core/api/generiert/fn/partnerorganisationen/partner-aendern';
import { partnerAnlegen } from '../../core/api/generiert/fn/partnerorganisationen/partner-anlegen';
import { partnerEntfernen } from '../../core/api/generiert/fn/partnerorganisationen/partner-entfernen';
import { partnerAlleTesten } from '../../core/api/generiert/fn/partnerorganisationen/partner-alle-testen';
import { partnerTesten } from '../../core/api/generiert/fn/partnerorganisationen/partner-testen';
import { partnertestEinstellen } from '../../core/api/generiert/fn/partnerorganisationen/partnertest-einstellen';
import type {
  PartnerartDto,
  PartnerDto,
  PartnerSpeichernDto,
  PartnertestDto,
  TypzuordnungDto,
} from '../../core/api/generiert/models';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Wahl beim Schlüssel: behalten, neu erzeugen, erhaltenen eintragen oder entfernen. */
export type Schluesselwahl = 'behalten' | 'neu' | 'eingeben' | 'entfernen';

/** Formular einer Vereinbarung. */
export interface Partnerformular {
  id: string | null;
  name: string;
  art: PartnerartDto;
  adresse: string;
  kennung: string;
  aktiv: boolean;
  schluesselwahl: Schluesselwahl;
  schluessel: string;
  alleGruppen: boolean;
  gruppen: string[];
  /** Typ des Partners → eigener Typ (leer = nicht zugeordnet). */
  typen: Record<string, string>;
}

export const leeresFormular = (): Partnerformular => ({
  id: null,
  name: '',
  art: 'Extern',
  adresse: '',
  kennung: '',
  aktiv: true,
  schluesselwahl: 'neu',
  schluessel: '',
  alleGruppen: true,
  gruppen: [],
  typen: {},
});

export function alsFormular(p: PartnerDto): Partnerformular {
  const typen: Record<string, string> = {};
  for (const z of p.typen) {
    typen[z.partnerTyp] = z.eigenerTyp;
  }
  return {
    id: p.id,
    name: p.name,
    art: p.art,
    adresse: p.adresse,
    kennung: p.kennung,
    aktiv: p.aktiv,
    schluesselwahl: 'behalten',
    schluessel: '',
    alleGruppen: p.alleGruppen,
    gruppen: [...p.gruppen],
    typen,
  };
}

/** Schlüsselfeld für die API: leer = behalten, «neu», «-» = entfernen, sonst der erhaltene. */
export function schluesselWert(f: Partnerformular): string | null {
  if (f.art === 'Intern') {
    return null;
  }
  switch (f.schluesselwahl) {
    case 'neu':
      return 'neu';
    case 'entfernen':
      return '-';
    case 'eingeben':
      return f.schluessel.trim() || null;
    default:
      return null;
  }
}

export function alsDaten(f: Partnerformular): PartnerSpeichernDto {
  const typen: TypzuordnungDto[] = Object.entries(f.typen)
    .filter(([, eigener]) => !!eigener)
    .map(([partnerTyp, eigenerTyp]) => ({ partnerTyp, eigenerTyp }));
  return {
    name: f.name.trim(),
    art: f.art,
    adresse: f.art === 'Extern' ? f.adresse.trim() || null : null,
    kennung: f.kennung.trim().toLowerCase(),
    aktiv: f.aktiv,
    schluessel: schluesselWert(f),
    alleGruppen: f.alleGruppen,
    gruppen: f.alleGruppen ? [] : f.gruppen,
    typen,
  };
}

/**
 * Verwaltung «Partnerorganisationen» (Recht «cfg_conn», PO-01, PO-03, PO-13): Vereinbarungen mit anderen
 * Instanzen (Adresse und gemeinsamer Schlüssel) oder Organisationen derselben Plattform, Freigabe der
 * Einsatzgruppen, Zuordnung der Einsatztypen und Verbindungstest in beide Richtungen.
 */
@Component({
  selector: 'sw-partner-verwaltung',
  imports: [TranslocoDirective, FormsModule, DatePipe, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('foederation.titel') }}</h2>
      <p class="hinweis">{{ t('foederation.hinweis') }}</p>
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
          <h3>{{ t('foederation.eigene') }}</h3>
          <p data-test="eigene">
            {{ t('foederation.eigene_kennung') }}: <code translate="no">{{ d.eigeneKennung }}</code>
            @if (d.eigeneAdresse) {
              <br />{{ t('foederation.eigene_adresse') }}:
              <code translate="no">{{ d.eigeneAdresse }}</code>
            } @else {
              <br /><small>{{ t('foederation.eigene_adresse_fehlt') }}</small>
            }
          </p>
        </sw-karte>

        @if (neuerSchluessel(); as s) {
          <sw-meldung art="erfolg" data-test="neuer-schluessel">
            {{ t('foederation.schluessel_einmal') }}
            <code translate="no" class="schluessel">{{ s }}</code>
            <button type="button" (click)="kopieren(s)">{{ t('foederation.kopieren') }}</button>
          </sw-meldung>
        }

        <sw-karte>
          <h3>{{ t('foederation.stiller_test') }}</h3>
          <p class="hinweis">{{ t('foederation.stiller_test_hinweis') }}</p>
          <label>
            <input
              type="checkbox"
              [checked]="d.taeglichTesten"
              [disabled]="aktion.laeuft()"
              (change)="taeglichSetzen($event)"
              data-test="taeglich"
            />
            {{ t('foederation.taeglich') }}
          </label>
          <div class="knoepfe">
            <button
              type="button"
              [disabled]="aktion.laeuft() || !d.partner.length"
              (click)="alleTesten()"
              data-test="alle-testen"
            >
              {{ t('foederation.alle_testen') }}
            </button>
            @if (d.letzterTest) {
              <small data-test="letzter-test"
                >{{ t('foederation.letzter_test') }}: {{ d.letzterTest | date: 'short' }}</small
              >
            }
          </div>
        </sw-karte>

        <sw-karte>
          <h3>{{ t('foederation.partner') }}</h3>
          @if (d.partner.length) {
            <table class="liste" data-test="liste">
              <thead>
                <tr>
                  <th>{{ t('foederation.name') }}</th>
                  <th>{{ t('foederation.art') }}</th>
                  <th>{{ t('foederation.status') }}</th>
                  <th></th>
                </tr>
              </thead>
              <tbody>
                @for (p of d.partner; track p.id) {
                  <tr [class.inaktiv]="!p.aktiv">
                    <td translate="no">
                      {{ p.name }}
                      <br /><small
                        >{{ p.art === 'Extern' ? p.adresse : '' }} · {{ p.kennung }}</small
                      >
                    </td>
                    <td>{{ t('foederation.art_' + p.art) }}</td>
                    <td data-test="status">
                      @if (p.ampel) {
                        <span
                          [class]="'ampel ' + p.ampel"
                          [title]="t('foederation.ampel_' + p.ampel)"
                          [attr.aria-label]="t('foederation.ampel_' + p.ampel)"
                          data-test="ampel"
                        ></span>
                      }
                      @if (!p.aktiv) {
                        {{ t('foederation.inaktiv') }}
                      } @else if (p.fehler) {
                        <span class="fehler">{{ t('fehler.' + p.fehler) }}</span>
                      } @else if (p.geprueft) {
                        ✓ {{ p.info?.name }} {{ p.info?.version }}
                      } @else {
                        {{ t('foederation.ungeprueft') }}
                      }
                    </td>
                    <td class="knoepfe">
                      <button type="button" (click)="bearbeiten(p)">
                        {{ t('allgemein.bearbeiten') }}
                      </button>
                      <button
                        type="button"
                        [disabled]="aktion.laeuft()"
                        (click)="testen(p)"
                        data-test="testen"
                      >
                        {{ t('foederation.testen') }}
                      </button>
                      <button type="button" class="gefahr" (click)="entfernen(p)">
                        {{
                          t(
                            nachfrage() === p.id
                              ? 'allgemein.wirklich_loeschen'
                              : 'allgemein.loeschen'
                          )
                        }}
                      </button>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          } @else {
            <p class="hinweis">{{ t('foederation.keine') }}</p>
          }
          @if (test(); as r) {
            <sw-meldung [art]="r.hin && r.zurueck ? 'erfolg' : 'fehler'" data-test="test">
              {{
                r.hin && r.zurueck
                  ? t('foederation.test_ok', { ms: r.ms, name: r.info?.name ?? '' })
                  : r.hin
                    ? t('foederation.test_halb') +
                      ' ' +
                      t('fehler.' + (r.fehler ?? 'foederation.antwort'))
                    : t('fehler.' + (r.fehler ?? 'foederation.antwort'))
              }}
            </sw-meldung>
          }
          <div class="knoepfe">
            <button type="button" (click)="neu()" data-test="neu">
              {{ t('foederation.neu') }}
            </button>
          </div>
        </sw-karte>

        @if (form(); as f) {
          <sw-karte data-test="formular">
            <h3>{{ t(f.id ? 'foederation.bearbeiten' : 'foederation.neu') }}</h3>
            <label class="feld">
              {{ t('foederation.name') }}
              <input name="name" maxlength="100" [(ngModel)]="f.name" data-test="name" />
            </label>
            <label class="feld">
              {{ t('foederation.art') }}
              <select name="art" [(ngModel)]="f.art" [disabled]="!!f.id" data-test="art">
                <option value="Extern">{{ t('foederation.art_Extern') }}</option>
                <option value="Intern">{{ t('foederation.art_Intern') }}</option>
              </select>
            </label>
            <p class="hinweis">{{ t('foederation.art_hinweis_' + f.art) }}</p>
            @if (f.art === 'Extern') {
              <label class="feld">
                {{ t('foederation.adresse') }}
                <input
                  name="adresse"
                  [(ngModel)]="f.adresse"
                  placeholder="https://swiftwater.example.ch"
                  data-test="adresse"
                />
              </label>
            }
            <label class="feld">
              {{ t('foederation.kennung') }}
              <input name="kennung" maxlength="40" [(ngModel)]="f.kennung" data-test="kennung" />
            </label>
            <p class="hinweis">{{ t('foederation.kennung_hinweis') }}</p>
            @if (f.art === 'Extern') {
              <label class="feld">
                {{ t('foederation.schluessel') }}
                <select name="wahl" [(ngModel)]="f.schluesselwahl" data-test="schluesselwahl">
                  @if (f.id) {
                    <option value="behalten">{{ t('foederation.schluessel_behalten') }}</option>
                  }
                  <option value="neu">{{ t('foederation.schluessel_neu') }}</option>
                  <option value="eingeben">{{ t('foederation.schluessel_eingeben') }}</option>
                  @if (f.id) {
                    <option value="entfernen">{{ t('foederation.schluessel_entfernen') }}</option>
                  }
                </select>
              </label>
              @if (f.schluesselwahl === 'eingeben') {
                <label class="feld">
                  {{ t('foederation.schluessel_erhalten') }}
                  <input
                    name="schluessel"
                    type="password"
                    autocomplete="off"
                    [(ngModel)]="f.schluessel"
                    placeholder="swf1_…"
                    data-test="schluessel"
                  />
                </label>
              }
              <p class="hinweis">{{ t('foederation.schluessel_hinweis') }}</p>
            }
            <label class="haken">
              <input type="checkbox" name="aktiv" [(ngModel)]="f.aktiv" />
              {{ t('foederation.aktiv') }}
            </label>

            <h4>{{ t('foederation.gruppen') }}</h4>
            <p class="hinweis">{{ t('foederation.gruppen_hinweis') }}</p>
            <label class="haken">
              <input type="checkbox" name="alle" [(ngModel)]="f.alleGruppen" data-test="alle" />
              {{ t('foederation.alle_gruppen') }}
            </label>
            @if (!f.alleGruppen) {
              @for (g of d.gruppen; track g.id) {
                <label class="haken" translate="no">
                  <input
                    type="checkbox"
                    [checked]="f.gruppen.includes(g.id)"
                    (change)="gruppeSetzen(f, g.id, $event)"
                  />
                  {{ g.name }}
                </label>
              }
            }

            <h4>{{ t('foederation.typen') }}</h4>
            @if (partnerTypen(f.id).length) {
              <p class="hinweis">{{ t('foederation.typen_hinweis') }}</p>
              <table class="liste" data-test="typen">
                <thead>
                  <tr>
                    <th>{{ t('foederation.typ_partner') }}</th>
                    <th>{{ t('foederation.typ_eigen') }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (pt of partnerTypen(f.id); track pt.id) {
                    <tr>
                      <td translate="no">{{ pt.name }}</td>
                      <td>
                        <select [name]="'typ-' + pt.id" [(ngModel)]="f.typen[pt.id]">
                          <option value="">{{ t('foederation.typ_keiner') }}</option>
                          @for (e of d.typen; track e.id) {
                            <option [value]="e.id" translate="no">{{ e.name }}</option>
                          }
                        </select>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            } @else {
              <p class="hinweis">{{ t('foederation.typen_erst_testen') }}</p>
            }

            <div class="knoepfe">
              <button
                type="button"
                [disabled]="aktion.laeuft()"
                (click)="speichern(f)"
                data-test="speichern"
              >
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="form.set(null)">{{ t('allgemein.abbrechen') }}</button>
            </div>
          </sw-karte>
        }
      }
    </section>
  `,
  styles: `
    .knoepfe {
      display: flex;
      gap: 0.5rem;
      flex-wrap: wrap;
      margin-top: 0.5rem;
    }
    .inaktiv {
      opacity: 0.6;
    }
    .ampel {
      display: inline-block;
      width: 0.8rem;
      height: 0.8rem;
      border-radius: 50%;
      margin-right: 0.35rem;
      vertical-align: middle;
    }
    .ampel.rot {
      background: #dc2626;
    }
    .ampel.gelb {
      background: #eab308;
    }
    .ampel.gruen {
      background: #16a34a;
    }
    .fehler {
      color: var(--sw-fehler, #b00020);
    }
    .schluessel {
      display: block;
      margin: 0.5rem 0;
      word-break: break-all;
      user-select: all;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PartnerVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(partnerAbfragen, { mandant }),
  });

  protected readonly form = signal<Partnerformular | null>(null);
  protected readonly neuerSchluessel = signal<string | null>(null);
  protected readonly test = signal<PartnertestDto | null>(null);
  protected readonly nachfrage = signal<string | null>(null);

  /** Einsatztypen des Partners aus dem letzten Test. */
  protected partnerTypen(id: string | null) {
    return this.daten.value()?.partner.find((p) => p.id === id)?.info?.typen ?? [];
  }

  protected neu(): void {
    this.neuerSchluessel.set(null);
    this.form.set(leeresFormular());
  }

  protected bearbeiten(p: PartnerDto): void {
    this.neuerSchluessel.set(null);
    this.form.set(alsFormular(p));
  }

  protected gruppeSetzen(f: Partnerformular, id: string, ereignis: Event): void {
    const an = (ereignis.target as HTMLInputElement).checked;
    f.gruppen = an ? [...f.gruppen, id] : f.gruppen.filter((g) => g !== id);
  }

  protected async speichern(f: Partnerformular): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = alsDaten(f);
    const ok = await this.aktion.ausfuehren('foederation.gespeichert', async () => {
      const r = f.id
        ? await this.api.invoke(partnerAendern, { mandant, id: f.id, body })
        : await this.api.invoke(partnerAnlegen, { mandant, body });
      this.neuerSchluessel.set(r.schluessel ?? null);
    });
    if (ok) {
      this.form.set(null);
      this.daten.reload();
    }
  }

  protected async testen(p: PartnerDto): Promise<void> {
    this.test.set(null);
    await this.aktion.ausfuehren(null, async () => {
      this.test.set(
        await this.api.invoke(partnerTesten, { mandant: this.kontext.kennung(), id: p.id }),
      );
    });
    this.daten.reload();
  }

  /** Stiller Test sofort für alle aktiven Partner (ER-10). */
  protected async alleTesten(): Promise<void> {
    this.test.set(null);
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren('foederation.alle_getestet', () =>
        this.api.invoke(partnerAlleTesten, { mandant }),
      )
    ) {
      this.daten.reload();
    }
  }

  protected async taeglichSetzen(ereignis: Event): Promise<void> {
    const taeglichTesten = (ereignis.target as HTMLInputElement).checked;
    const mandant = this.kontext.kennung();
    await this.aktion.ausfuehren('foederation.gespeichert', () =>
      this.api.invoke(partnertestEinstellen, { mandant, body: { taeglichTesten } }),
    );
    this.daten.reload();
  }

  /** Zweiter Klick entfernt. */
  protected async entfernen(p: PartnerDto): Promise<void> {
    if (this.nachfrage() !== p.id) {
      this.nachfrage.set(p.id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('foederation.entfernt', () =>
        this.api.invoke(partnerEntfernen, { mandant: this.kontext.kennung(), id: p.id }),
      )
    ) {
      this.form.set(null);
      this.daten.reload();
    }
  }

  protected async kopieren(text: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      this.aktion.meldung.set({ text: 'foederation.kopiert', fehler: false });
    } catch {
      this.aktion.meldung.set({ text: 'foederation.kopieren_fehler', fehler: true });
    }
  }
}
