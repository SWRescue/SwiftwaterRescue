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
import { objektartenAbfragen } from '../../core/api/generiert/fn/geodaten/objektarten-abfragen';
import { karteneinstellungenAendern } from '../../core/api/generiert/fn/lage-verwaltung/karteneinstellungen-aendern';
import { lagefunktionenAendern } from '../../core/api/generiert/fn/lage-verwaltung/lagefunktionen-aendern';
import { lageverwaltungAbfragen } from '../../core/api/generiert/fn/lage-verwaltung/lageverwaltung-abfragen';
import { objektartenAendern } from '../../core/api/generiert/fn/lage-verwaltung/objektarten-aendern';
import { standorteVerwalten } from '../../core/api/generiert/fn/lage-verwaltung/standorte-verwalten';
import { KarteneinstellungenDto } from '../../core/api/generiert/models/karteneinstellungen-dto';
import { ObjektartVorgabeDto } from '../../core/api/generiert/models/objektart-vorgabe-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { Konfiguration } from '../einsatzkonfiguration/konfiguration';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { UnwetterEinstellungen } from '../umwelt/unwetter-einstellungen';

const FARBE = '#1d7fd1';

interface FunktionenEntwurf {
  navigationAus: string[];
  navigationStandard: string;
  vergleich: string;
  absucheSichtweite: number;
  absucheVerblassen: number;
}

/** Liste umschalten (Kontrollkästchen über einer Liste von Schlüsseln). */
export function umschalten(liste: string[], wert: string, an: boolean): string[] {
  return an ? [...new Set([...liste, wert])] : liste.filter((w) => w !== wert);
}

/** Einstellungen der Lage: Karten und Symbole (KA-13 bis KA-15, MB-13), Funktionen (MB-12, AS-05) und Objektarten (MB-16). */
@Component({
  selector: 'sw-lage-einstellungen',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    Karte,
    Meldung,
    UnwetterEinstellungen,
  ],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <h2>{{ t('lageeinstellungen.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (daten.error()) {
        <sw-meldung>{{ t(fehler(daten.error())) }}</sw-meldung>
      }
      @if (daten.value(); as d) {
        @if (karteRecht() && karte(); as k) {
          <sw-karte [titel]="t('lageeinstellungen.karten')">
            <form swAenderungen (ngSubmit)="karteSpeichern(k)" data-test="karte-form">
              <p class="hinweis">{{ t('lageeinstellungen.karten_hinweis') }}</p>
              <div class="tabelle">
                <table class="liste" data-test="kartenkatalog">
                  <tbody>
                    @for (s of k.reihenfolge; track s; let erst = $first; let letzt = $last) {
                      @if (katalog().get(s); as eintrag) {
                        <tr>
                          <td>
                            <label class="zeile">
                              <input
                                type="checkbox"
                                [name]="'k' + s"
                                [disabled]="!eintrag.verfuegbar"
                                [ngModel]="k.karten.includes(s)"
                                (ngModelChange)="k.karten = umschalten(k.karten, s, $event)"
                              />
                              {{ eintrag.karte.name }}
                            </label>
                            <small class="hinweis">
                              {{ eintrag.gebiet }} · {{ eintrag.lizenz }}
                              @if (!eintrag.verfuegbar) {
                                · {{ eintrag.hinweis }}
                              }
                            </small>
                          </td>
                          <td class="knoepfe">
                            <button
                              type="button"
                              [disabled]="erst"
                              [attr.aria-label]="t('standorte.hoch')"
                              (click)="reihen(k, s, -1)"
                            >
                              ↑
                            </button>
                            <button
                              type="button"
                              [disabled]="letzt"
                              [attr.aria-label]="t('standorte.runter')"
                              (click)="reihen(k, s, 1)"
                            >
                              ↓
                            </button>
                          </td>
                        </tr>
                      }
                    }
                  </tbody>
                </table>
              </div>
              <label class="feld">
                {{ t('lageeinstellungen.standard') }}
                <select name="standard" [(ngModel)]="k.standardKarte">
                  @for (s of k.karten; track s) {
                    <option [ngValue]="s">{{ katalog().get(s)?.karte?.name ?? s }}</option>
                  }
                </select>
              </label>
              @if (typen().length) {
                <fieldset>
                  <legend>{{ t('lageeinstellungen.je_typ') }}</legend>
                  @for (tk of k.kartenJeTyp; track tk.einsatztypId) {
                    <label class="feld">
                      <span translate="no">{{ typname(tk.einsatztypId) }}</span>
                      <select [name]="'typ' + tk.einsatztypId" [(ngModel)]="tk.standard">
                        <option [ngValue]="null">{{ t('lageeinstellungen.wie_org') }}</option>
                        @for (s of k.karten; track s) {
                          <option [ngValue]="s">{{ katalog().get(s)?.karte?.name ?? s }}</option>
                        }
                      </select>
                    </label>
                    <div class="zeile">
                      @for (s of k.karten; track s) {
                        <label class="zeile">
                          <input
                            type="checkbox"
                            [name]="'typ' + tk.einsatztypId + s"
                            [ngModel]="!tk.aus.includes(s)"
                            (ngModelChange)="tk.aus = umschalten(tk.aus, s, !$event)"
                          />
                          {{ katalog().get(s)?.karte?.name ?? s }}
                        </label>
                      }
                    </div>
                  }
                </fieldset>
              }
              <label class="feld">
                {{ t('lageeinstellungen.koordinatensystem') }}
                <select name="ks" [(ngModel)]="k.koordinatensystem">
                  @for (ks of d.koordinatensysteme; track ks) {
                    <option [ngValue]="ks">{{ t('lageeinstellungen.ks.' + ks) }}</option>
                  }
                </select>
              </label>
              <label class="feld">
                {{ t('lageeinstellungen.naehe') }}
                <input
                  name="naehe"
                  type="number"
                  min="0"
                  max="200"
                  step="any"
                  [(ngModel)]="k.standortNaeheKm"
                />
                <small class="hinweis">{{ t('lageeinstellungen.naehe_hinweis') }}</small>
              </label>
              <fieldset>
                <legend>{{ t('lageeinstellungen.symbole') }}</legend>
                @for (satz of d.symbolsaetze; track satz[0]) {
                  <label class="feld zeile">
                    <input
                      type="checkbox"
                      [name]="'satz' + satz[0]"
                      [ngModel]="k.symbolsaetze.includes(satz[0])"
                      (ngModelChange)="k.symbolsaetze = umschalten(k.symbolsaetze, satz[0], $event)"
                    />
                    {{ satz[1] }}
                  </label>
                }
                <div class="symbole" data-test="symbole">
                  @for (s of d.symbole; track s.schluessel) {
                    @if (k.symbolsaetze.includes(s.satz)) {
                      <label class="symbol" [title]="s.name">
                        <input
                          type="checkbox"
                          [name]="'sym' + s.schluessel"
                          [ngModel]="!k.symboleAus.includes(s.schluessel)"
                          (ngModelChange)="
                            k.symboleAus = umschalten(k.symboleAus, s.schluessel, !$event)
                          "
                        />
                        <img [src]="'sym/' + s.schluessel + '.svg'" alt="" width="28" height="28" />
                        <small>{{ s.name }}</small>
                      </label>
                    }
                  }
                </div>
                <label class="feld zeile">
                  <input name="ohneSymbol" type="checkbox" [(ngModel)]="k.ohneSymbol" />
                  {{ t('lageeinstellungen.ohne_symbol') }}
                </label>
              </fieldset>
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
            </form>
          </sw-karte>
        }

        @if (funktionenRecht() && funktionen(); as f) {
          <sw-karte [titel]="t('lageeinstellungen.funktionen')">
            <form swAenderungen (ngSubmit)="funktionenSpeichern(f)" data-test="funktionen-form">
              <label class="feld">
                {{ t('lageeinstellungen.vergleich') }}
                <input name="vergleich" [(ngModel)]="f.vergleich" inputmode="decimal" />
                <small class="hinweis">{{ t('lageeinstellungen.vergleich_hinweis') }}</small>
              </label>
              <label class="feld">
                {{ t('lageeinstellungen.sichtweite') }}
                <input
                  name="sicht"
                  type="number"
                  min="0"
                  max="200"
                  [(ngModel)]="f.absucheSichtweite"
                />
              </label>
              <label class="feld">
                {{ t('lageeinstellungen.verblassen') }}
                <input
                  name="verblassen"
                  type="number"
                  min="1"
                  max="48"
                  [(ngModel)]="f.absucheVerblassen"
                />
              </label>
              <fieldset>
                <legend>{{ t('lageeinstellungen.navigation') }}</legend>
                @for (n of d.navigationsApps; track n) {
                  <label class="feld zeile">
                    <input
                      type="checkbox"
                      [name]="'nav' + n"
                      [ngModel]="!f.navigationAus.includes(n)"
                      (ngModelChange)="f.navigationAus = umschalten(f.navigationAus, n, !$event)"
                    />
                    {{ t('lageeinstellungen.nav.' + n) }}
                  </label>
                }
                <label class="feld">
                  {{ t('lageeinstellungen.standard') }}
                  <select name="navStandard" [(ngModel)]="f.navigationStandard">
                    @for (n of d.navigationsApps; track n) {
                      @if (!f.navigationAus.includes(n)) {
                        <option [ngValue]="n">{{ t('lageeinstellungen.nav.' + n) }}</option>
                      }
                    }
                  </select>
                </label>
              </fieldset>
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
            </form>
          </sw-karte>
        }

        @if (geoRecht() && objektarten(); as arten) {
          <sw-karte [titel]="t('lageeinstellungen.objektarten')">
            <form
              swAenderungen
              (ngSubmit)="objektartenSpeichern(arten)"
              data-test="objektarten-form"
            >
              <p class="hinweis">{{ t('lageeinstellungen.objektarten_hinweis') }}</p>
              <div class="tabelle">
                <table class="liste">
                  <thead>
                    <tr>
                      <th>{{ t('lageeinstellungen.objektart') }}</th>
                      <th>{{ t('lageeinstellungen.im_einsatz') }}</th>
                      <th>{{ t('standorte.kategorie') }}</th>
                      <th>{{ t('vorlage.kuerzel') }}</th>
                      <th>{{ t('lage.farbe') }}</th>
                      <th>{{ t('lageeinstellungen.nur_punkt') }}</th>
                    </tr>
                  </thead>
                  <tbody>
                    @for (a of arten; track a.art) {
                      <tr>
                        <td>{{ artname(a.art) }}</td>
                        <td>
                          <input type="checkbox" [name]="'ie' + a.art" [(ngModel)]="a.imEinsatz" />
                        </td>
                        <td>
                          <select [name]="'kat' + a.art" [(ngModel)]="a.kategorieId">
                            <option [ngValue]="null">{{ t('standorte.ohne_kategorie') }}</option>
                            @for (k of kategorien(); track k.id) {
                              <option [ngValue]="k.id" translate="no">{{ k.name }}</option>
                            }
                          </select>
                        </td>
                        <td>
                          <input
                            [name]="'kz' + a.art"
                            [(ngModel)]="a.kuerzel"
                            maxlength="4"
                            size="4"
                          />
                        </td>
                        <td>
                          <input type="color" [name]="'f' + a.art" [(ngModel)]="a.farbe" />
                        </td>
                        <td>
                          <input type="checkbox" [name]="'np' + a.art" [(ngModel)]="a.nurPunkt" />
                        </td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
            </form>
          </sw-karte>
        }
      } @else if (!daten.error()) {
        <p>{{ t('allgemein.laedt') }}</p>
      }
      @if (karteRecht()) {
        <sw-unwetter-einstellungen />
      }
    </section>
  `,
  styles: `
    .symbole {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
      margin: 0.5rem 0;
    }
    .symbol {
      display: flex;
      flex-direction: column;
      align-items: center;
      width: 5.5rem;
      text-align: center;
      font-size: 0.75rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LageEinstellungen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly umschalten = umschalten;
  protected readonly karteRecht = this.kontext.darf('cfg_map');
  protected readonly funktionenRecht = this.kontext.darf('cfg_func');
  protected readonly geoRecht = this.kontext.darf('geo');

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(lageverwaltungAbfragen, { mandant }),
  });
  private readonly arten = resource({ loader: () => this.api.invoke(objektartenAbfragen) });
  private readonly standorte = resource({
    params: () => (this.geoRecht() && this.kontext.kennung()) || undefined,
    loader: ({ params: mandant }) => this.api.invoke(standorteVerwalten, { mandant }),
  });

  protected readonly karte = signal<KarteneinstellungenDto | null>(null);
  protected readonly funktionen = signal<FunktionenEntwurf | null>(null);
  protected readonly objektarten = signal<ObjektartVorgabeDto[] | null>(null);

  protected readonly katalog = computed(
    () => new Map((this.daten.value()?.katalog ?? []).map((k) => [k.karte.schluessel, k])),
  );
  protected readonly typen = computed(() =>
    (this.konfiguration.daten.value()?.einsatztypen ?? []).filter((t) => t.aktiv),
  );
  protected readonly kategorien = computed(() => this.standorte.value()?.kategorien ?? []);

  constructor() {
    // Entwürfe aus dem geladenen Stand; Einsatztypen ohne eigene Einstellung ergänzen.
    effect(() => {
      const d = this.daten.value();
      if (!d) {
        return;
      }
      const k = structuredClone(d.karte);
      for (const typ of this.typen()) {
        if (!k.kartenJeTyp.some((x) => x.einsatztypId === typ.id)) {
          k.kartenJeTyp.push({ einsatztypId: typ.id, standard: null, aus: [] });
        }
      }
      k.reihenfolge = [
        ...k.reihenfolge,
        ...d.katalog.map((e) => e.karte.schluessel).filter((s) => !k.reihenfolge.includes(s)),
      ];
      this.karte.set(k);
      this.funktionen.set({
        navigationAus: [...d.funktionen.navigationAus],
        navigationStandard: d.funktionen.navigationStandard,
        vergleich: d.funktionen.vergleichsgeschwindigkeiten.join('; '),
        absucheSichtweite: Number(d.funktionen.absucheSichtweite),
        absucheVerblassen: Number(d.funktionen.absucheVerblassen),
      });
      this.objektarten.set(
        d.objektarten.map((a) => ({ ...a, farbe: a.farbe ?? FARBE, kuerzel: a.kuerzel ?? '' })),
      );
    });
  }

  protected typname(id: string): string {
    return this.typen().find((t) => t.id === id)?.name ?? '';
  }

  protected artname(art: string): string {
    return this.arten.value()?.find((a) => a.schluessel === art)?.bezeichnung ?? art;
  }

  protected reihen(k: KarteneinstellungenDto, s: string, richtung: number): void {
    const i = k.reihenfolge.indexOf(s);
    const j = i + richtung;
    if (i < 0 || j < 0 || j >= k.reihenfolge.length) {
      return;
    }
    const neu = [...k.reihenfolge];
    [neu[i], neu[j]] = [neu[j], neu[i]];
    this.karte.set({ ...k, reihenfolge: neu });
  }

  protected async karteSpeichern(k: KarteneinstellungenDto): Promise<void> {
    const body: KarteneinstellungenDto = {
      ...k,
      standortNaeheKm: Number(k.standortNaeheKm),
      kartenJeTyp: k.kartenJeTyp.filter(
        (x) => x.standard || x.aus.some((s) => k.karten.includes(s)),
      ),
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(karteneinstellungenAendern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected async funktionenSpeichern(f: FunktionenEntwurf): Promise<void> {
    const vergleich = f.vergleich
      .split(/[;\s]+/)
      .filter(Boolean)
      .map((w) => Number(w.replace(',', '.')));
    if (vergleich.some((v) => !isFinite(v))) {
      this.aktion.meldung.set({ text: 'fehler.lage.vergleich_ungueltig', fehler: true });
      return;
    }
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(lagefunktionenAendern, {
        mandant: this.kontext.kennung(),
        body: {
          navigationAus: f.navigationAus,
          navigationStandard: f.navigationStandard,
          vergleichsgeschwindigkeiten: vergleich,
          absucheSichtweite: Number(f.absucheSichtweite),
          absucheVerblassen: Number(f.absucheVerblassen),
        },
      }),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected async objektartenSpeichern(arten: ObjektartVorgabeDto[]): Promise<void> {
    // Ohne eigene Farbe bleibt die Farbe leer, solange der Vorschlag nicht geändert wurde.
    const vorher = new Map((this.daten.value()?.objektarten ?? []).map((a) => [a.art, a]));
    const body = arten.map((a) => ({
      ...a,
      kuerzel: a.kuerzel?.trim() || null,
      farbe: !vorher.get(a.art)?.farbe && a.farbe === FARBE ? null : a.farbe,
    }));
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(objektartenAendern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
    }
  }
}
