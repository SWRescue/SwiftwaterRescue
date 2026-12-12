import { Deaktiviert } from '../../shared/verwaltung/deaktiviert';
import { Ladefehler } from '../../shared/verwaltung/ladefehler';
import { Listenleiste, passt } from '../../shared/verwaltung/listenleiste';
import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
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
import { standortAendern } from '../../core/api/generiert/fn/lage-verwaltung/standort-aendern';
import { standortAnlegen } from '../../core/api/generiert/fn/lage-verwaltung/standort-anlegen';
import { standortLoeschen } from '../../core/api/generiert/fn/lage-verwaltung/standort-loeschen';
import { standortQuelle } from '../../core/api/generiert/fn/lage-verwaltung/standort-quelle';
import { standortVerschieben } from '../../core/api/generiert/fn/lage-verwaltung/standort-verschieben';
import { standorteAbgleichen } from '../../core/api/generiert/fn/lage-verwaltung/standorte-abgleichen';
import { standorteVerwalten } from '../../core/api/generiert/fn/lage-verwaltung/standorte-verwalten';
import { standorteigenschaftAendern } from '../../core/api/generiert/fn/lage-verwaltung/standorteigenschaft-aendern';
import { standorteigenschaftAnlegen } from '../../core/api/generiert/fn/lage-verwaltung/standorteigenschaft-anlegen';
import { standorteigenschaftLoeschen } from '../../core/api/generiert/fn/lage-verwaltung/standorteigenschaft-loeschen';
import { standorteigenschaftVerschieben } from '../../core/api/generiert/fn/lage-verwaltung/standorteigenschaft-verschieben';
import { standortkategorieAendern } from '../../core/api/generiert/fn/lage-verwaltung/standortkategorie-aendern';
import { standortkategorieAnlegen } from '../../core/api/generiert/fn/lage-verwaltung/standortkategorie-anlegen';
import { standortkategorieLoeschen } from '../../core/api/generiert/fn/lage-verwaltung/standortkategorie-loeschen';
import { standortkategorieVerschieben } from '../../core/api/generiert/fn/lage-verwaltung/standortkategorie-verschieben';
import { AbgleichDto } from '../../core/api/generiert/models/abgleich-dto';
import { FesterStandortDto } from '../../core/api/generiert/models/fester-standort-dto';
import { Lageform } from '../../core/api/generiert/models/lageform';
import { StandortWirkung } from '../../core/api/generiert/models/standort-wirkung';
import { StandorteigenschaftDto } from '../../core/api/generiert/models/standorteigenschaft-dto';
import { StandortkategorieDto } from '../../core/api/generiert/models/standortkategorie-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';

export const FORMEN: Lageform[] = ['Punkt', 'Linie', 'Bereich'];
export const WIRKUNGEN: StandortWirkung[] = ['Anzeige', 'Warnung', 'Sperre', 'Schwall'];

interface StandortEntwurf {
  id: string | null;
  name: string;
  kategorieId: string | null;
  form: Lageform;
  punkte: string;
  navigation: string;
  eigenschaften: string[];
  kuerzel: string;
  farbe: string;
  mitFarbe: boolean;
  beschreibung: string;
  aktiv: boolean;
}

interface KategorieEntwurf {
  id: string | null;
  name: string;
  eingeblendet: boolean;
  priorisiert: boolean;
}

interface EigenschaftEntwurf {
  id: string | null;
  name: string;
  wirkung: StandortWirkung;
  symbol: string;
  farbe: string;
  mitFarbe: boolean;
  aktiv: boolean;
}

/** Zeilen «Breite, Länge[, Notiz]» in Punkte; null bei einer ungültigen Zeile. */
export function zeilenLesen(text: string): { p: [number, number]; notiz: string | null }[] | null {
  const aus: { p: [number, number]; notiz: string | null }[] = [];
  for (const zeile of text.split('\n')) {
    if (!zeile.trim()) {
      continue;
    }
    const teile = zeile.split(/[,;\s]+/).filter(Boolean);
    const b = Number(teile[0]);
    const l = Number(teile[1]);
    if (teile.length < 2 || !isFinite(b) || !isFinite(l) || Math.abs(b) > 90 || Math.abs(l) > 180) {
      return null;
    }
    aus.push({ p: [b, l], notiz: teile.slice(2).join(' ') || null });
  }
  return aus;
}

const zahl = (w: number | string) => Number(w);

/** Feste Standorte mit Kategorien und Eigenschaften (MB-07 bis MB-09, MB-17); Recht «Karte einstellen» bzw. «Geodaten abgleichen». */
@Component({
  selector: 'sw-feste-standorte',
  imports: [
    Listenleiste,
    Deaktiviert,
    Ladefehler,
    AenderungenMelden,
    TranslocoDirective,
    FormsModule,
    Karte,
    Meldung,
  ],
  template: `
    <section *transloco="let t">
      <sw-listenleiste
        [titel]="t('standorte.titel')"
        [anzahl]="(daten.value()?.standorte ?? []).length"
        [(suche)]="suche"
      />
      <sw-ladefehler [fehler]="daten.error()" (erneut)="daten.reload()" />
      <div class="knoepfe">
        @if (karte()) {
          <button type="button" (click)="neu()" data-test="standort-neu">
            {{ t('standorte.neu') }}
          </button>
        }
        @if (geo()) {
          <button
            type="button"
            [disabled]="aktion.laeuft()"
            (click)="abgleichen()"
            data-test="abgleichen"
          >
            {{ t('standorte.abgleichen') }}
          </button>
        }
      </div>
      <p class="hinweis">{{ t('standorte.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (abgleich(); as a) {
        <sw-meldung art="erfolg" data-test="abgleich">{{
          t('standorte.abgleich_ergebnis', {
            geprueft: a.geprueft,
            geaendert: a.geaendert,
            entfernt: a.entfernt,
            fehlgeschlagen: a.fehlgeschlagen,
          })
        }}</sw-meldung>
      }
      @if (daten.error()) {
        <sw-meldung>{{ t(fehler(daten.error())) }}</sw-meldung>
      }

      @if (entwurf(); as e) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="speichern(e)" data-test="standort-form">
            <label class="feld">
              {{ t('standorte.name') }}
              <input name="name" [(ngModel)]="e.name" required maxlength="80" />
            </label>
            <label class="feld">
              {{ t('standorte.kategorie') }}
              <select name="kategorie" [(ngModel)]="e.kategorieId">
                <option [ngValue]="null">{{ t('standorte.ohne_kategorie') }}</option>
                @for (k of kategorien(); track k.id) {
                  <option [ngValue]="k.id" translate="no">{{ k.name }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('lage.form') }}
              <select name="form" [(ngModel)]="e.form">
                @for (f of formen; track f) {
                  <option [ngValue]="f">{{ t('lage.formen.' + f) }}</option>
                }
              </select>
            </label>
            <label class="feld">
              {{ t('standorte.punkte') }}
              <textarea
                name="punkte"
                rows="4"
                [(ngModel)]="e.punkte"
                required
                data-test="punkte"
              ></textarea>
              <small class="hinweis">{{ t('standorte.punkte_hinweis') }}</small>
            </label>
            @if (eigenschaften().length) {
              <fieldset>
                <legend>{{ t('standorte.eigenschaften') }}</legend>
                @for (ei of eigenschaften(); track ei.id) {
                  <label class="feld zeile">
                    <input
                      type="checkbox"
                      [name]="'ei' + ei.id"
                      [ngModel]="e.eigenschaften.includes(ei.id)"
                      (ngModelChange)="umschalten(e.eigenschaften, ei.id, $event)"
                    />
                    <span translate="no">{{ ei.name }}</span>
                    <span class="chip">{{ t('standorte.wirkung.' + ei.wirkung) }}</span>
                  </label>
                }
              </fieldset>
            }
            <label class="feld">
              {{ t('vorlage.kuerzel') }}
              <input name="kuerzel" [(ngModel)]="e.kuerzel" maxlength="4" />
            </label>
            <label class="feld zeile">
              <input name="mitFarbe" type="checkbox" [(ngModel)]="e.mitFarbe" />
              {{ t('vorlage.eigene_farbe') }}
              @if (e.mitFarbe) {
                <input name="farbe" type="color" [(ngModel)]="e.farbe" />
              }
            </label>
            <label class="feld">
              {{ t('vorlage.beschreibung') }}
              <textarea
                name="beschreibung"
                [(ngModel)]="e.beschreibung"
                maxlength="2000"
              ></textarea>
            </label>
            <label class="feld">
              {{ t('standorte.navigation') }}
              <textarea name="navigation" rows="2" [(ngModel)]="e.navigation"></textarea>
              <small class="hinweis">{{ t('standorte.navigation_hinweis') }}</small>
            </label>
            <label class="feld zeile">
              <input name="aktiv" type="checkbox" [(ngModel)]="e.aktiv" />
              {{ t('einsatztyp.aktiv') }}
            </label>
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="entwurf.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
              @if (e.id) {
                <button
                  class="gefahr"
                  type="button"
                  [disabled]="aktion.laeuft()"
                  (click)="loeschen('standort', e.id)"
                >
                  {{
                    t(nachfrage() === e.id ? 'allgemein.wirklich_loeschen' : 'allgemein.loeschen')
                  }}
                </button>
              }
            </div>
          </form>
        </sw-karte>
      }

      @for (g of gruppen(); track g.id) {
        <h3 translate="no">{{ g.name }}</h3>
        <div class="tabelle">
          <table class="liste" [attr.data-test]="'standorte-' + (g.id ?? 'ohne')">
            <tbody>
              @for (s of g.standorte; track s.id; let erst = $first; let letzt = $last) {
                <tr>
                  <td>
                    <span class="punkt" [style.background]="farbe(s.farbe)"></span>
                    <span translate="no">{{ s.name }}</span>
                    @if (s.kuerzel) {
                      <span class="chip" translate="no">{{ s.kuerzel }}</span>
                    }
                    <span class="chip">{{ t('lage.formen.' + s.form) }}</span>
                    @if (s.quelle; as q) {
                      <span class="chip" [attr.data-test]="'quelle-' + s.id">{{
                        t('standorte.quelle.' + (q.status ?? 'Ungeprueft'))
                      }}</span>
                    }
                  </td>
                  <td class="knoepfe">
                    @if (karte()) {
                      <button type="button" (click)="bearbeiten(s)">
                        {{ t('organisation.bearbeiten') }}
                      </button>
                      <button
                        type="button"
                        [disabled]="erst || aktion.laeuft()"
                        [attr.aria-label]="t('standorte.hoch')"
                        (click)="verschieben('standort', s.id, -1)"
                      >
                        ↑
                      </button>
                      <button
                        type="button"
                        [disabled]="letzt || aktion.laeuft()"
                        [attr.aria-label]="t('standorte.runter')"
                        (click)="verschieben('standort', s.id, 1)"
                      >
                        ↓
                      </button>
                    }
                    @if (geo() && s.quelle; as q) {
                      @if (q.status === 'Geaendert' || q.status === 'Entfernt') {
                        <button
                          type="button"
                          [disabled]="aktion.laeuft()"
                          (click)="quelle(s.id, 'bestaetigen')"
                        >
                          {{ t('standorte.bestaetigen') }}
                        </button>
                      }
                      @if (q.status === 'Geaendert') {
                        <button
                          type="button"
                          [disabled]="aktion.laeuft()"
                          (click)="quelle(s.id, 'uebernehmen')"
                        >
                          {{ t('standorte.uebernehmen') }}
                        </button>
                      }
                      <button
                        type="button"
                        [disabled]="aktion.laeuft()"
                        (click)="quelle(s.id, 'loesen')"
                      >
                        {{ t('standorte.loesen') }}
                      </button>
                    }
                  </td>
                </tr>
              } @empty {
                <tr>
                  <td class="hinweis">{{ t('standorte.keine') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }

      <sw-deaktiviert [anzahl]="deaktivierte().length" schluessel="standorte">
        <div class="tabelle">
          <table class="liste" data-test="standorte-deaktiviert">
            <tbody>
              @for (s of deaktivierte(); track s.id) {
                <tr>
                  <td>
                    <span class="punkt" [style.background]="farbe(s.farbe)"></span>
                    <span translate="no">{{ s.name }}</span>
                  </td>
                  <td class="knoepfe">
                    @if (karte()) {
                      <button type="button" (click)="bearbeiten(s)">
                        {{ t('organisation.bearbeiten') }}
                      </button>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </sw-deaktiviert>

      @if (karte()) {
        <h3>{{ t('standorte.kategorien') }}</h3>
        <p class="hinweis">{{ t('standorte.kategorien_hinweis') }}</p>
        @if (kategorie(); as k) {
          <sw-karte>
            <form swAenderungen (ngSubmit)="kategorieSpeichern(k)" data-test="kategorie-form">
              <label class="feld">
                {{ t('standorte.name') }}
                <input name="kname" [(ngModel)]="k.name" required maxlength="80" />
              </label>
              <label class="feld zeile">
                <input name="eingeblendet" type="checkbox" [(ngModel)]="k.eingeblendet" />
                {{ t('standorte.eingeblendet') }}
              </label>
              <label class="feld zeile">
                <input name="priorisiert" type="checkbox" [(ngModel)]="k.priorisiert" />
                {{ t('standorte.priorisiert') }}
              </label>
              <small class="hinweis">{{ t('standorte.priorisiert_hinweis') }}</small>
              <div class="knoepfe">
                <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                  {{ t('allgemein.speichern') }}
                </button>
                <button type="button" (click)="kategorie.set(null)">
                  {{ t('allgemein.abbrechen') }}
                </button>
                @if (k.id) {
                  <button
                    class="gefahr"
                    type="button"
                    [disabled]="aktion.laeuft()"
                    (click)="loeschen('kategorie', k.id)"
                  >
                    {{
                      t(nachfrage() === k.id ? 'allgemein.wirklich_loeschen' : 'allgemein.loeschen')
                    }}
                  </button>
                }
              </div>
            </form>
          </sw-karte>
        }
        <div class="tabelle">
          <table class="liste" data-test="kategorien">
            <tbody>
              @for (k of kategorien(); track k.id; let erst = $first; let letzt = $last) {
                <tr>
                  <td>
                    <span translate="no">{{ k.name }}</span>
                    @if (!k.eingeblendet) {
                      <span class="chip">{{ t('standorte.ausgeblendet') }}</span>
                    }
                    @if (k.priorisiert) {
                      <span class="chip">{{ t('standorte.priorisiert') }}</span>
                    }
                  </td>
                  <td class="knoepfe">
                    <button
                      type="button"
                      [disabled]="erst || aktion.laeuft()"
                      [attr.aria-label]="t('standorte.hoch')"
                      (click)="verschieben('kategorie', k.id, -1)"
                    >
                      ↑
                    </button>
                    <button
                      type="button"
                      [disabled]="letzt || aktion.laeuft()"
                      [attr.aria-label]="t('standorte.runter')"
                      (click)="verschieben('kategorie', k.id, 1)"
                    >
                      ↓
                    </button>
                    <button type="button" (click)="kategorieBearbeiten(k)">
                      {{ t('organisation.bearbeiten') }}
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <button type="button" (click)="kategorieBearbeiten(null)" data-test="kategorie-neu">
          {{ t('standorte.kategorie_neu') }}
        </button>

        <h3>{{ t('standorte.eigenschaften') }}</h3>
        <p class="hinweis">{{ t('standorte.eigenschaften_hinweis') }}</p>
        @if (eigenschaft(); as ei) {
          <sw-karte>
            <form swAenderungen (ngSubmit)="eigenschaftSpeichern(ei)" data-test="eigenschaft-form">
              <label class="feld">
                {{ t('standorte.name') }}
                <input name="ename" [(ngModel)]="ei.name" required maxlength="80" />
              </label>
              <label class="feld">
                {{ t('standorte.wirkung_titel') }}
                <select name="wirkung" [(ngModel)]="ei.wirkung">
                  @for (w of wirkungen; track w) {
                    <option [ngValue]="w">{{ t('standorte.wirkung.' + w) }}</option>
                  }
                </select>
                <small class="hinweis">{{ t('standorte.wirkung_hinweis.' + ei.wirkung) }}</small>
              </label>
              <label class="feld">
                {{ t('lage.symbol') }}
                <input name="symbol" [(ngModel)]="ei.symbol" maxlength="8" />
              </label>
              <label class="feld zeile">
                <input name="emitFarbe" type="checkbox" [(ngModel)]="ei.mitFarbe" />
                {{ t('vorlage.eigene_farbe') }}
                @if (ei.mitFarbe) {
                  <input name="efarbe" type="color" [(ngModel)]="ei.farbe" />
                }
              </label>
              <label class="feld zeile">
                <input name="eaktiv" type="checkbox" [(ngModel)]="ei.aktiv" />
                {{ t('einsatztyp.aktiv') }}
              </label>
              <div class="knoepfe">
                <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                  {{ t('allgemein.speichern') }}
                </button>
                <button type="button" (click)="eigenschaft.set(null)">
                  {{ t('allgemein.abbrechen') }}
                </button>
                @if (ei.id) {
                  <button
                    class="gefahr"
                    type="button"
                    [disabled]="aktion.laeuft()"
                    (click)="loeschen('eigenschaft', ei.id)"
                  >
                    {{
                      t(
                        nachfrage() === ei.id ? 'allgemein.wirklich_loeschen' : 'allgemein.loeschen'
                      )
                    }}
                  </button>
                }
              </div>
            </form>
          </sw-karte>
        }
        <div class="tabelle">
          <table class="liste" data-test="eigenschaften">
            <tbody>
              @for (ei of eigenschaften(); track ei.id; let erst = $first; let letzt = $last) {
                <tr>
                  <td>
                    @if (ei.farbe) {
                      <span class="punkt" [style.background]="farbe(ei.farbe)"></span>
                    }
                    @if (ei.symbol) {
                      <span translate="no">{{ ei.symbol }}</span>
                    }
                    <span translate="no">{{ ei.name }}</span>
                    <span class="chip">{{ t('standorte.wirkung.' + ei.wirkung) }}</span>
                    @if (!ei.aktiv) {
                      <span class="chip">{{ t('einsatztyp.inaktiv') }}</span>
                    }
                  </td>
                  <td class="knoepfe">
                    <button
                      type="button"
                      [disabled]="erst || aktion.laeuft()"
                      [attr.aria-label]="t('standorte.hoch')"
                      (click)="verschieben('eigenschaft', ei.id, -1)"
                    >
                      ↑
                    </button>
                    <button
                      type="button"
                      [disabled]="letzt || aktion.laeuft()"
                      [attr.aria-label]="t('standorte.runter')"
                      (click)="verschieben('eigenschaft', ei.id, 1)"
                    >
                      ↓
                    </button>
                    <button type="button" (click)="eigenschaftBearbeiten(ei)">
                      {{ t('organisation.bearbeiten') }}
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <button type="button" (click)="eigenschaftBearbeiten(null)" data-test="eigenschaft-neu">
          {{ t('standorte.eigenschaft_neu') }}
        </button>
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FesteStandorte {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;
  protected readonly formen = FORMEN;
  protected readonly wirkungen = WIRKUNGEN;
  protected readonly karte = this.kontext.darf('cfg_map');
  protected readonly geo = this.kontext.darf('geo');

  protected readonly entwurf = signal<StandortEntwurf | null>(null);
  protected readonly kategorie = signal<KategorieEntwurf | null>(null);
  protected readonly eigenschaft = signal<EigenschaftEntwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly abgleich = signal<AbgleichDto | null>(null);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(standorteVerwalten, { mandant }),
  });
  protected readonly kategorien = computed(() => this.daten.value()?.kategorien ?? []);
  protected readonly eigenschaften = computed(() => this.daten.value()?.eigenschaften ?? []);

  /** Standorte je Kategorie, ohne Kategorie am Schluss. */
  protected readonly suche = signal('');
  private readonly gefiltert = computed(() =>
    (this.daten.value()?.standorte ?? []).filter((s) => passt(this.suche(), s.name, s.kuerzel)),
  );
  /** Deaktivierte Standorte getrennt in einer zugeklappten Gruppe (VW-10). */
  protected readonly deaktivierte = computed(() => this.gefiltert().filter((s) => !s.aktiv));
  protected readonly gruppen = computed(() => {
    const standorte = this.gefiltert().filter((s) => s.aktiv);
    const gruppen = this.kategorien().map((k) => ({
      id: k.id as string | null,
      name: k.name,
      standorte: standorte.filter((s) => s.kategorieId === k.id),
    }));
    const ohne = standorte.filter((s) => !this.kategorien().some((k) => k.id === s.kategorieId));
    if (ohne.length || !gruppen.length) {
      gruppen.push({ id: null, name: '–', standorte: ohne });
    }
    return gruppen;
  });

  protected umschalten(liste: string[], id: string, an: boolean): void {
    const i = liste.indexOf(id);
    if (an && i < 0) {
      liste.push(id);
    } else if (!an && i >= 0) {
      liste.splice(i, 1);
    }
  }

  protected neu(): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      id: null,
      name: '',
      kategorieId: this.kategorien()[0]?.id ?? null,
      form: 'Punkt',
      punkte: '',
      navigation: '',
      eigenschaften: [],
      kuerzel: '',
      farbe: '#1d7fd1',
      mitFarbe: false,
      beschreibung: '',
      aktiv: true,
    });
  }

  protected bearbeiten(s: FesterStandortDto): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      id: s.id,
      name: s.name,
      kategorieId: s.kategorieId ?? null,
      form: s.form,
      punkte: s.punkte.map((p) => `${zahl(p[0])}, ${zahl(p[1])}`).join('\n'),
      navigation: s.navigation
        .map((n) => `${zahl(n.breite)}, ${zahl(n.laenge)}${n.notiz ? ' ' + n.notiz : ''}`)
        .join('\n'),
      eigenschaften: [...s.eigenschaften],
      kuerzel: s.kuerzel ?? '',
      farbe: s.farbe ?? '#1d7fd1',
      mitFarbe: !!s.farbe,
      beschreibung: s.beschreibung ?? '',
      aktiv: s.aktiv,
    });
  }

  protected async speichern(e: StandortEntwurf): Promise<void> {
    const punkte = zeilenLesen(e.punkte);
    const navigation = zeilenLesen(e.navigation);
    if (!punkte || !navigation || !punkte.length) {
      this.aktion.meldung.set({ text: 'fehler.lage.koordinaten_ungueltig', fehler: true });
      return;
    }
    const mandant = this.kontext.kennung();
    const body = {
      name: e.name.trim(),
      kategorieId: e.kategorieId,
      form: e.form,
      punkte: punkte.map((z) => z.p),
      navigation: navigation.map((z) => ({ breite: z.p[0], laenge: z.p[1], notiz: z.notiz })),
      eigenschaften: e.eigenschaften,
      kuerzel: leer(e.kuerzel),
      farbe: e.mitFarbe ? e.farbe : null,
      beschreibung: leer(e.beschreibung),
      aktiv: e.aktiv,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      e.id
        ? this.api.invoke(standortAendern, { mandant, id: e.id, body })
        : this.api.invoke(standortAnlegen, { mandant, body }),
    );
    if (ok) {
      this.entwurf.set(null);
      this.daten.reload();
    }
  }

  protected kategorieBearbeiten(k: StandortkategorieDto | null): void {
    this.nachfrage.set(null);
    this.kategorie.set(
      k
        ? { id: k.id, name: k.name, eingeblendet: k.eingeblendet, priorisiert: !!k.priorisiert }
        : { id: null, name: '', eingeblendet: true, priorisiert: false },
    );
  }

  protected async kategorieSpeichern(k: KategorieEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      name: k.name.trim(),
      eingeblendet: k.eingeblendet,
      priorisiert: k.priorisiert,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      k.id
        ? this.api.invoke(standortkategorieAendern, { mandant, id: k.id, body })
        : this.api.invoke(standortkategorieAnlegen, { mandant, body }),
    );
    if (ok) {
      this.kategorie.set(null);
      this.daten.reload();
    }
  }

  protected eigenschaftBearbeiten(e: StandorteigenschaftDto | null): void {
    this.nachfrage.set(null);
    this.eigenschaft.set({
      id: e?.id ?? null,
      name: e?.name ?? '',
      wirkung: e?.wirkung ?? 'Anzeige',
      symbol: e?.symbol ?? '',
      farbe: e?.farbe ?? '#d1301d',
      mitFarbe: !!e?.farbe,
      aktiv: e?.aktiv ?? true,
    });
  }

  protected async eigenschaftSpeichern(e: EigenschaftEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      name: e.name.trim(),
      wirkung: e.wirkung,
      symbol: leer(e.symbol),
      farbe: e.mitFarbe ? e.farbe : null,
      aktiv: e.aktiv,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      e.id
        ? this.api.invoke(standorteigenschaftAendern, { mandant, id: e.id, body })
        : this.api.invoke(standorteigenschaftAnlegen, { mandant, body }),
    );
    if (ok) {
      this.eigenschaft.set(null);
      this.daten.reload();
    }
  }

  protected async verschieben(
    was: 'standort' | 'kategorie' | 'eigenschaft',
    id: string,
    richtung: number,
  ): Promise<void> {
    const p = { mandant: this.kontext.kennung(), id, body: { richtung } };
    const ok = await this.aktion.ausfuehren(null, () =>
      was === 'standort'
        ? this.api.invoke(standortVerschieben, p)
        : was === 'kategorie'
          ? this.api.invoke(standortkategorieVerschieben, p)
          : this.api.invoke(standorteigenschaftVerschieben, p),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected async loeschen(
    was: 'standort' | 'kategorie' | 'eigenschaft',
    id: string,
  ): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    const p = { mandant: this.kontext.kennung(), id };
    const ok = await this.aktion.ausfuehren('standorte.geloescht', () =>
      was === 'standort'
        ? this.api.invoke(standortLoeschen, p)
        : was === 'kategorie'
          ? this.api.invoke(standortkategorieLoeschen, p)
          : this.api.invoke(standorteigenschaftLoeschen, p),
    );
    if (ok) {
      this.nachfrage.set(null);
      this.entwurf.set(null);
      this.kategorie.set(null);
      this.eigenschaft.set(null);
      this.daten.reload();
    }
  }

  protected async quelle(id: string, aktion: string): Promise<void> {
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(standortQuelle, { mandant: this.kontext.kennung(), id, body: { aktion } }),
    );
    if (ok) {
      this.daten.reload();
    }
  }

  protected async abgleichen(): Promise<void> {
    this.abgleich.set(null);
    await this.aktion.ausfuehren(null, async () => {
      this.abgleich.set(
        await this.api.invoke(standorteAbgleichen, { mandant: this.kontext.kennung() }),
      );
    });
    this.daten.reload();
  }
}
