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
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { ablageVerwaltungAbfragen } from '../../core/api/generiert/fn/dokumente/ablage-verwaltung-abfragen';
import { ablageeinstellungenAendern } from '../../core/api/generiert/fn/dokumente/ablageeinstellungen-aendern';
import { ordnerAendern } from '../../core/api/generiert/fn/dokumente/ordner-aendern';
import { ordnerAnlegen } from '../../core/api/generiert/fn/dokumente/ordner-anlegen';
import { ordnerLoeschen } from '../../core/api/generiert/fn/dokumente/ordner-loeschen';
import { ordnerVerschieben } from '../../core/api/generiert/fn/dokumente/ordner-verschieben';
import { ordnerVerwaltungAbfragen } from '../../core/api/generiert/fn/dokumente/ordner-verwaltung-abfragen';
import { rollenAbfragen } from '../../core/api/generiert/fn/organisation/rollen-abfragen';
import { AblageeinstellungenDto } from '../../core/api/generiert/models/ablageeinstellungen-dto';
import { OrdnerDto } from '../../core/api/generiert/models/ordner-dto';
import { ZugriffDto } from '../../core/api/generiert/models/zugriff-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { liste } from '../kommunikation-verwaltung/konnektivitaet';
import { umschalten } from '../lage-verwaltung/lage-einstellungen';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { baum, groesse } from './dateien';

/** Ordner im Formular; ohne Id = neu. */
interface OrdnerEntwurf {
  id: string | null;
  elternId: string | null;
  name: string;
  teilbar: boolean;
  lesen: ZugriffDto;
  redaktion: ZugriffDto;
  vorschlagen: ZugriffDto;
}

/** Einstellungen im Formular mit der Liste der Endungen als Text. */
interface EinstellungenEntwurf extends AblageeinstellungenDto {
  endungenText: string;
}

const ZUGRIFFE = ['lesen', 'redaktion', 'vorschlagen'] as const;

/**
 * Verwaltung «Dokumentenablage» mit dem Recht «Dokumentenablage verwalten»: Ordner mit Zugriff je Gruppe und
 * Benutzerrolle (DO-03), Reihenfolge und Einstellungen wie Dateitypen, Grenzen, Abschnitte und Freigaben (DO-02,
 * DO-11, DO-12, DO-14).
 */
@Component({
  selector: 'sw-ablage-verwaltung',
  imports: [AenderungenMelden, Zahlbereich, TranslocoDirective, FormsModule, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('ablageverwaltung.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (ordner.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }

      <sw-karte [titel]="t('ablageverwaltung.ordner')">
        <table class="tabelle" data-test="ordner">
          <tbody>
            @for (z of ordnerBaum(); track z.o.id; let i = $index) {
              <tr>
                <td [style.padding-left.rem]="0.4 + z.tiefe * 1.2">
                  📁 <span translate="no">{{ z.o.name }}</span>
                  @if (z.o.eingeschraenkt) {
                    🔒
                  }
                  @if (z.o.teilbar) {
                    <span class="chip">{{ t('ablageverwaltung.teilbar') }}</span>
                  }
                </td>
                <td>
                  <small>
                    {{ t('ablageverwaltung.eintraege', { anzahl: z.o.eintraege }) }} ·
                    {{ t('ablageverwaltung.personen', { anzahl: z.o.personen ?? 0 }) }}
                  </small>
                </td>
                <td class="knoepfe">
                  <button
                    type="button"
                    [attr.aria-label]="t('ablageverwaltung.hoch')"
                    (click)="schieben(z.o, -1)"
                  >
                    ↑
                  </button>
                  <button
                    type="button"
                    [attr.aria-label]="t('ablageverwaltung.runter')"
                    (click)="schieben(z.o, 1)"
                  >
                    ↓
                  </button>
                  <button type="button" (click)="neu(z.o.id)">
                    {{ t('ablageverwaltung.unterordner') }}
                  </button>
                  <button type="button" (click)="bearbeiten(z.o)">
                    {{ t('allgemein.bearbeiten') }}
                  </button>
                  <button type="button" class="gefahr" (click)="loeschen(z.o.id)">
                    {{
                      t(
                        nachfrage() === z.o.id
                          ? 'allgemein.wirklich_loeschen'
                          : 'allgemein.loeschen'
                      )
                    }}
                  </button>
                </td>
              </tr>
            } @empty {
              <tr>
                <td class="hinweis">{{ t('ablageverwaltung.keine_ordner') }}</td>
              </tr>
            }
          </tbody>
        </table>
        <button type="button" data-test="neuer-ordner" (click)="neu(null)">
          {{ t('ablageverwaltung.neuer_ordner') }}
        </button>
      </sw-karte>

      @if (entwurf(); as f) {
        <sw-karte
          [titel]="t(f.id ? 'ablageverwaltung.ordner_bearbeiten' : 'ablageverwaltung.neuer_ordner')"
        >
          <form swAenderungen (ngSubmit)="speichern(f)" data-test="ordner-form">
            <label class="feld">
              {{ t('ablageverwaltung.name') }}
              <input name="name" required maxlength="80" [(ngModel)]="f.name" />
            </label>
            <label class="feld">
              {{ t('ablageverwaltung.eltern') }}
              <select name="eltern" [(ngModel)]="f.elternId">
                <option [ngValue]="null">{{ t('ablageverwaltung.oberste_ebene') }}</option>
                @for (z of ordnerBaum(); track z.o.id) {
                  @if (z.o.id !== f.id) {
                    <option [ngValue]="z.o.id" translate="no">
                      {{ einzug(z.tiefe) }}{{ z.o.name }}
                    </option>
                  }
                }
              </select>
            </label>
            <label class="feld zeile">
              <input name="teilbar" type="checkbox" [(ngModel)]="f.teilbar" />
              {{ t('ablageverwaltung.teilbar_lang') }}
            </label>
            @for (art of zugriffe; track art) {
              <fieldset>
                <legend>{{ t('ablageverwaltung.zugriff.' + art) }}</legend>
                <label class="zeile">
                  <input
                    type="checkbox"
                    [checked]="f[art].alle"
                    (change)="f[art] = { ...f[art], alle: !f[art].alle }"
                  />
                  {{ t('ablageverwaltung.alle') }}
                </label>
                @if (!f[art].alle) {
                  @for (g of gruppen(); track g.id) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="f[art].gruppen.includes(g.id)"
                        (change)="
                          f[art] = {
                            ...f[art],
                            gruppen: umschalten(
                              f[art].gruppen,
                              g.id,
                              !f[art].gruppen.includes(g.id)
                            ),
                          }
                        "
                      />
                      <span translate="no">{{ g.name }}</span>
                    </label>
                  }
                  @for (r of rollen.value() ?? []; track r.id) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="f[art].rollen.includes(r.id)"
                        (change)="
                          f[art] = {
                            ...f[art],
                            rollen: umschalten(f[art].rollen, r.id, !f[art].rollen.includes(r.id)),
                          }
                        "
                      />
                      <span translate="no">{{ r.name }}</span>
                    </label>
                  }
                }
              </fieldset>
            }
            <p class="hinweis">{{ t('ablageverwaltung.zugriff_hinweis') }}</p>
            <div class="knoepfe">
              <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="entwurf.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }

      @if (einstellungen(); as e) {
        <sw-karte [titel]="t('ablageverwaltung.einstellungen')">
          <form swAenderungen (ngSubmit)="einstellungenSpeichern(e)" data-test="einstellungen">
            @if (daten.value(); as d) {
              <p class="hinweis">
                {{ t('ablageverwaltung.belegt', { mb: gr(d.belegtBytes), max: e.speicherMb }) }}
              </p>
              <fieldset>
                <legend>{{ t('ablageverwaltung.dateitypen') }}</legend>
                @for (k of d.katalog; track k.code) {
                  <label class="zeile">
                    <input
                      type="checkbox"
                      [checked]="e.dateitypen.includes(k.code)"
                      (change)="
                        e.dateitypen = umschalten(
                          e.dateitypen,
                          k.code,
                          !e.dateitypen.includes(k.code)
                        )
                      "
                    />
                    {{ t('ablageverwaltung.typ.' + k.code) }}
                    <small translate="no">({{ k.endungen.join(', ') }})</small>
                  </label>
                }
              </fieldset>
              <label class="feld">
                {{ t('ablageverwaltung.endungen') }}
                <input name="endungen" [(ngModel)]="e.endungenText" />
                <small class="hinweis">{{ t('ablageverwaltung.endungen_hinweis') }}</small>
              </label>
              <label class="feld">
                {{ t('ablageverwaltung.datei_mb') }}
                <input name="datei" type="number" min="1" max="100" [(ngModel)]="e.dateiMb" />
              </label>
              <label class="feld">
                {{ t('ablageverwaltung.speicher_mb') }}
                <input name="speicher" type="number" min="10" [(ngModel)]="e.speicherMb" />
              </label>
              <label class="feld">
                {{ t('ablageverwaltung.versionen') }}
                <input name="versionen" type="number" min="1" max="50" [(ngModel)]="e.versionen" />
              </label>
              <label class="feld">
                {{ t('ablageverwaltung.offline_mb') }}
                <input name="offline" type="number" min="0" [(ngModel)]="e.offlineMb" />
              </label>
              <fieldset>
                <legend>{{ t('ablageverwaltung.abschnitte') }}</legend>
                @for (a of d.alleAbschnitte; track a) {
                  <label class="zeile">
                    <input
                      type="checkbox"
                      [checked]="e.abschnitte.includes(a)"
                      (change)="
                        e.abschnitte = umschalten(e.abschnitte, a, !e.abschnitte.includes(a))
                      "
                    />
                    {{ t('dokumente.abschnitt.' + a) }}
                  </label>
                }
              </fieldset>
              <label class="feld zeile">
                <input name="personen" type="checkbox" [(ngModel)]="e.personenOrdnen" />
                {{ t('ablageverwaltung.personen_ordnen') }}
              </label>
              <fieldset>
                <legend>{{ t('ablageverwaltung.extern') }}</legend>
                <label class="zeile">
                  <input name="nurteil" type="checkbox" [(ngModel)]="e.nurTeilbare" />
                  {{ t('ablageverwaltung.nur_teilbare') }}
                </label>
                <label class="zeile">
                  <input name="exhl" type="checkbox" [(ngModel)]="e.externHerunterladen" />
                  {{ t('ablageverwaltung.extern_herunterladen') }}
                </label>
                <label class="feld">
                  {{ t('ablageverwaltung.extern_pro_stunde') }}
                  <input
                    name="exps"
                    type="number"
                    min="1"
                    max="1000"
                    [(ngModel)]="e.externProStunde"
                  />
                </label>
              </fieldset>
              <div class="knoepfe">
                <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                  {{ t('allgemein.speichern') }}
                </button>
              </div>
            }
          </form>
        </sw-karte>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AblageVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly umschalten = umschalten;
  protected readonly gr = groesse;
  protected readonly zugriffe = ZUGRIFFE;
  private readonly rollenUndBenutzer = [this.kontext.darf('uroles'), this.kontext.darf('users')];
  private readonly rollenSehen = computed(() => this.rollenUndBenutzer.some((r) => r()));
  protected readonly entwurf = signal<OrdnerEntwurf | null>(null);
  protected readonly einstellungen = signal<EinstellungenEntwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);

  protected readonly ordner = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(ordnerVerwaltungAbfragen, { mandant }),
  });
  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(ablageVerwaltungAbfragen, { mandant }),
  });
  /** Benutzerrollen nur mit dem Recht, sie zu sehen; sonst bleibt die Auswahl bei den Gruppen. */
  protected readonly rollen = resource({
    params: () => (this.rollenSehen() && this.kontext.kennung()) || undefined,
    loader: ({ params: mandant }) => this.api.invoke(rollenAbfragen, { mandant }),
  });

  protected readonly ordnerBaum = computed(() => baum(this.ordner.value() ?? []));
  protected readonly gruppen = computed(() =>
    (this.kontext.gruppen.value() ?? []).filter((g) => g.aktiv),
  );

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.einstellungen.set({
          ...d.einstellungen,
          dateitypen: [...d.einstellungen.dateitypen],
          abschnitte: [...d.einstellungen.abschnitte],
          endungenText: d.einstellungen.endungen.join(', '),
        });
      }
    });
  }

  /** Einzug in Auswahllisten mit geschützten Leerzeichen. */
  protected einzug(tiefe: number): string {
    return '\u00a0\u00a0'.repeat(tiefe);
  }

  protected neu(elternId: string | null): void {
    const alle: ZugriffDto = { alle: true, gruppen: [], rollen: [] };
    const niemand: ZugriffDto = { alle: false, gruppen: [], rollen: [] };
    this.entwurf.set({
      id: null,
      elternId,
      name: '',
      teilbar: false,
      lesen: alle,
      redaktion: niemand,
      vorschlagen: alle,
    });
  }

  protected bearbeiten(o: OrdnerDto): void {
    this.entwurf.set({
      id: o.id,
      elternId: o.elternId,
      name: o.name,
      teilbar: o.teilbar,
      lesen: { ...o.lesen },
      redaktion: { ...o.redaktion },
      vorschlagen: { ...o.vorschlagen },
    });
  }

  protected async speichern(f: OrdnerEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      elternId: f.elternId,
      name: f.name,
      teilbar: f.teilbar,
      lesen: f.lesen,
      redaktion: f.redaktion,
      vorschlagen: f.vorschlagen,
    };
    const alt = this.ordner.value()?.find((o) => o.id === f.id);
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', async () => {
        if (!f.id) {
          await this.api.invoke(ordnerAnlegen, { mandant, body });
          return;
        }
        await this.api.invoke(ordnerAendern, { mandant, id: f.id, body });
        if (alt && alt.elternId !== f.elternId) {
          await this.api.invoke(ordnerVerschieben, {
            mandant,
            id: f.id,
            body: { ziel: f.elternId, reihenfolge: 0 },
          });
        }
      })
    ) {
      this.entwurf.set(null);
      this.ordner.reload();
    }
  }

  /** Verschiebt einen Ordner unter seinen Geschwistern und nummeriert diese neu. */
  protected async schieben(o: OrdnerDto, richtung: number): Promise<void> {
    const geschwister = this.ordnerBaum()
      .map((z) => z.o)
      .filter((x) => x.elternId === o.elternId);
    const i = geschwister.findIndex((x) => x.id === o.id);
    const j = i + richtung;
    if (i < 0 || j < 0 || j >= geschwister.length) return;
    [geschwister[i], geschwister[j]] = [geschwister[j], geschwister[i]];
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren(null, async () => {
        for (const [k, x] of geschwister.entries()) {
          if (Number(x.reihenfolge) !== k) {
            await this.api.invoke(ordnerVerschieben, {
              mandant,
              id: x.id,
              body: { ziel: x.elternId, reihenfolge: k },
            });
          }
        }
      })
    ) {
      this.ordner.reload();
    }
  }

  protected async loeschen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren('dokumente.geloescht', () =>
        this.api.invoke(ordnerLoeschen, { mandant: this.kontext.kennung(), id }),
      )
    ) {
      this.ordner.reload();
    }
  }

  protected async einstellungenSpeichern(e: EinstellungenEntwurf): Promise<void> {
    const { endungenText, ...rest } = e;
    const body: AblageeinstellungenDto = {
      ...rest,
      endungen: liste(endungenText).map((x) => x.replace(/^\./, '').toLowerCase()),
      dateiMb: Number(e.dateiMb),
      speicherMb: Number(e.speicherMb),
      versionen: Number(e.versionen),
      offlineMb: Number(e.offlineMb),
      externProStunde: Number(e.externProStunde),
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(ablageeinstellungenAendern, { mandant: this.kontext.kennung(), body }),
      )
    ) {
      this.daten.reload();
    }
  }
}
