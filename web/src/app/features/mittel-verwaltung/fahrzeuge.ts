import { NgTemplateOutlet } from '@angular/common';
import { Deaktiviert } from '../../shared/verwaltung/deaktiviert';
import { Ladefehler } from '../../shared/verwaltung/ladefehler';
import { Listenleiste, passt } from '../../shared/verwaltung/listenleiste';
import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import { rueckfrage } from '../../shared/verwaltung/aenderungen';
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
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { fahrzeugAendern } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeug-aendern';
import { fahrzeugAnlegen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeug-anlegen';
import { fahrzeugLoeschen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeug-loeschen';
import { fahrzeugStandortSetzen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeug-standort-setzen';
import { fahrzeugVerladen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeug-verladen';
import { fahrzeugartAendern } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeugart-aendern';
import { fahrzeugartAnlegen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeugart-anlegen';
import { fahrzeugartLoeschen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeugart-loeschen';
import { fahrzeugeinstellungenAendern } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeugeinstellungen-aendern';
import { fahrzeugverwaltungAbfragen } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeugverwaltung-abfragen';
import { FahrzeugDto } from '../../core/api/generiert/models/fahrzeug-dto';
import { FahrzeugartDto } from '../../core/api/generiert/models/fahrzeugart-dto';
import { FahrzeugeinstellungenDto } from '../../core/api/generiert/models/fahrzeugeinstellungen-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';

type Reiter = 'fahrzeuge' | 'arten' | 'einstellungen';

interface FahrzeugEntwurf {
  id: string | null;
  name: string;
  beschreibung: string;
  artId: string;
  kuerzel: string;
  farbe: string;
  uuid: string;
  major: number | null;
  minor: number | null;
  mac: string;
  reihenfolge: number;
  gesamtMax: number | null;
  traegerId: string | null;
  bisherigerTraeger: string | null;
  breite: number | null;
  laenge: number | null;
}

interface ArtEntwurf {
  id: string | null;
  name: string;
  symbol: string;
  reihenfolge: number;
  aktiv: boolean;
  nimmtPersonen: boolean;
  wasserfahrzeug: boolean;
  gesamtMax: number | null;
  /** Höchstzahl je aufnehmbarer Art; fehlender Eintrag = nicht aufnehmbar, leer = unbeschränkt. */
  aufnahmen: Record<string, { an: boolean; max: number | null }>;
}

interface EinstellungEntwurf extends FahrzeugeinstellungenDto {
  weitere: string;
}

const zahl = (w: number | string | null | undefined): number | null =>
  w == null || w === '' ? null : Number(w);

/**
 * Verwaltung «Fahrzeuge» (FZ-01 bis FZ-03, FZ-05 bis FZ-08, FZ-11, FZ-13, BE-12) mit dem Recht «Karte einstellen»:
 * Fahrzeuge mit Beacon, Fahrzeugarten mit Aufnahmeregeln und die Einstellungen der Organisation.
 */
@Component({
  selector: 'sw-fahrzeugverwaltung',
  imports: [
    NgTemplateOutlet,
    Listenleiste,
    Deaktiviert,
    Ladefehler,
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    Karte,
    Meldung,
  ],
  template: `
    <section *transloco="let t">
      <h2>{{ t('fahrzeug.titel') }}</h2>
      <div class="reiter" role="tablist">
        @for (r of reiterListe; track r) {
          <button
            type="button"
            role="tab"
            [attr.aria-selected]="reiter() === r"
            (click)="reiter.set(r)"
            [attr.data-test]="'reiter-' + r"
          >
            {{ t('fahrzeug.reiter_' + r) }}
          </button>
        }
      </div>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      <sw-ladefehler [fehler]="daten.error()" (erneut)="daten.reload()" />
      @switch (reiter()) {
        @case ('fahrzeuge') {
          <sw-listenleiste
            [titel]="t('fahrzeug.reiter_fahrzeuge')"
            [neuText]="t('fahrzeug.neu')"
            [anzahl]="fahrzeuge().length"
            [(suche)]="suche"
            test="fahrzeug-neu"
            (neu)="fahrzeugNeu()"
          />
          @if (fahrzeugEntwurf(); as e) {
            <sw-karte>
              <form swAenderungen (ngSubmit)="fahrzeugSpeichern(e)" data-test="fahrzeug-form">
                <label class="feld">
                  {{ t('fahrzeug.name') }}
                  <input name="name" [(ngModel)]="e.name" required maxlength="60" />
                </label>
                <label class="feld">
                  {{ t('fahrzeug.art') }}
                  <select name="art" [(ngModel)]="e.artId" required>
                    @for (a of arten(); track a.id) {
                      <option [ngValue]="a.id" translate="no">{{ a.name }}</option>
                    }
                  </select>
                </label>
                <label class="feld">
                  {{ t('fahrzeug.kuerzel') }}
                  <input name="kuerzel" [(ngModel)]="e.kuerzel" maxlength="6" />
                </label>
                <label class="feld zeile">
                  {{ t('fahrzeug.farbe') }}
                  <input name="farbe" type="color" [(ngModel)]="e.farbe" />
                </label>
                <label class="feld">
                  {{ t('fahrzeug.beschreibung') }}
                  <textarea
                    name="beschreibung"
                    [(ngModel)]="e.beschreibung"
                    maxlength="500"
                  ></textarea>
                </label>
                <fieldset>
                  <legend>{{ t('fahrzeug.beacon') }}</legend>
                  <small class="hinweis">{{ t('fahrzeug.beacon_hinweis') }}</small>
                  <label class="feld">
                    {{ t('fahrzeug.uuid') }}
                    <input
                      name="uuid"
                      [(ngModel)]="e.uuid"
                      [placeholder]="einstellungen()?.standardUuid ?? ''"
                    />
                  </label>
                  <label class="feld">
                    {{ t('fahrzeug.major') }}
                    <input name="major" type="number" min="0" max="65535" [(ngModel)]="e.major" />
                  </label>
                  <label class="feld">
                    {{ t('fahrzeug.minor') }}
                    <input name="minor" type="number" min="0" max="65535" [(ngModel)]="e.minor" />
                  </label>
                  <label class="feld">
                    {{ t('fahrzeug.mac') }}
                    <input name="mac" [(ngModel)]="e.mac" placeholder="AA:BB:CC:DD:EE:FF" />
                  </label>
                </fieldset>
                <label class="feld">
                  {{ t('fahrzeug.reihenfolge') }}
                  <input name="reihenfolge" type="number" [(ngModel)]="e.reihenfolge" />
                </label>
                <label class="feld">
                  {{ t('fahrzeug.gesamt_max') }}
                  <input
                    name="gesamtMax"
                    type="number"
                    min="0"
                    max="99"
                    [(ngModel)]="e.gesamtMax"
                    [placeholder]="t('fahrzeug.wie_art')"
                  />
                </label>
                @if (e.id) {
                  <label class="feld">
                    {{ t('fahrzeug.traeger') }}
                    <select name="traeger" [(ngModel)]="e.traegerId">
                      <option [ngValue]="null">{{ t('fahrzeug.kein_traeger') }}</option>
                      @for (f of traegerFuer(e); track f.id) {
                        <option [ngValue]="f.id" translate="no">{{ f.name }}</option>
                      }
                    </select>
                  </label>
                  <fieldset>
                    <legend>{{ t('fahrzeug.standort') }}</legend>
                    <small class="hinweis">{{ t('fahrzeug.standort_hinweis') }}</small>
                    <label class="feld">
                      {{ t('vorlage.breite') }}
                      <input
                        name="breite"
                        type="number"
                        step="any"
                        min="-90"
                        max="90"
                        [(ngModel)]="e.breite"
                      />
                    </label>
                    <label class="feld">
                      {{ t('vorlage.laenge') }}
                      <input
                        name="laenge"
                        type="number"
                        step="any"
                        min="-180"
                        max="180"
                        [(ngModel)]="e.laenge"
                      />
                    </label>
                  </fieldset>
                }
                <div class="knoepfe">
                  <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                    {{ t('allgemein.speichern') }}
                  </button>
                  <button type="button" (click)="fahrzeugEntwurf.set(null)">
                    {{ t('allgemein.abbrechen') }}
                  </button>
                  @if (e.id) {
                    <button
                      class="gefahr"
                      type="button"
                      [disabled]="aktion.laeuft()"
                      (click)="fahrzeugLoeschen(e.id)"
                      data-test="fahrzeug-loeschen"
                    >
                      {{
                        t(
                          nachfrage() === e.id
                            ? 'allgemein.wirklich_loeschen'
                            : 'allgemein.loeschen'
                        )
                      }}
                    </button>
                  }
                </div>
              </form>
            </sw-karte>
          }
          <div class="tabelle">
            <table class="liste" data-test="fahrzeuge">
              <tbody>
                @for (f of gefilterteFahrzeuge(); track f.id) {
                  <tr>
                    <td>
                      <span class="punkt" [style.background]="farbe(f.farbe)"></span>
                      <span translate="no">{{ f.name }}</span>
                      @if (f.kuerzel) {
                        <span class="chip" translate="no">{{ f.kuerzel }}</span>
                      }
                      @if (f.nichtEinsatzbereit) {
                        <span class="chip warnung">{{ t('fahrzeug.nicht_einsatzbereit') }}</span>
                      }
                      @if (zahl(f.offeneMaengel); as n) {
                        <span class="chip">{{ t('fahrzeug.maengel_anzahl', { n }) }}</span>
                      }
                    </td>
                    <td translate="no">{{ artName(f.artId) }}</td>
                    <td>
                      @if (f.major !== null && f.major !== undefined) {
                        <span translate="no">{{ f.major }}/{{ f.minor }}</span>
                      } @else {
                        <span class="hinweis">{{ t('fahrzeug.ohne_beacon') }}</span>
                      }
                      @if (zahl(f.batterieProzent); as b) {
                        <span class="chip" [class.warnung]="b < 20">{{ b }} %</span>
                      }
                    </td>
                    <td>
                      <button type="button" (click)="fahrzeugBearbeiten(f)">
                        {{ t('organisation.bearbeiten') }}
                      </button>
                    </td>
                  </tr>
                } @empty {
                  <tr>
                    <td class="hinweis">{{ t('fahrzeug.keine') }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
        @case ('arten') {
          <div class="knoepfe">
            <button type="button" (click)="artNeu()" data-test="art-neu">
              {{ t('fahrzeug.art_neu') }}
            </button>
          </div>
          @if (artEntwurf(); as e) {
            <sw-karte>
              <form swAenderungen (ngSubmit)="artSpeichern(e)" data-test="art-form">
                <label class="feld">
                  {{ t('fahrzeug.name') }}
                  <input name="name" [(ngModel)]="e.name" required maxlength="60" />
                </label>
                <label class="feld">
                  {{ t('fahrzeug.symbol') }}
                  <input name="symbol" [(ngModel)]="e.symbol" maxlength="40" />
                </label>
                <label class="feld">
                  {{ t('fahrzeug.reihenfolge') }}
                  <input name="reihenfolge" type="number" [(ngModel)]="e.reihenfolge" />
                </label>
                <label class="feld zeile">
                  <input name="aktiv" type="checkbox" [(ngModel)]="e.aktiv" />
                  {{ t('einsatztyp.aktiv') }}
                </label>
                <label class="feld zeile">
                  <input name="personen" type="checkbox" [(ngModel)]="e.nimmtPersonen" />
                  {{ t('fahrzeug.nimmt_personen') }}
                </label>
                <label class="feld zeile">
                  <input name="wasser" type="checkbox" [(ngModel)]="e.wasserfahrzeug" />
                  {{ t('fahrzeug.wasserfahrzeug') }}
                </label>
                <fieldset>
                  <legend>{{ t('fahrzeug.aufnahmen') }}</legend>
                  <small class="hinweis">{{ t('fahrzeug.aufnahmen_hinweis') }}</small>
                  @for (a of arten(); track a.id) {
                    @if (e.aufnahmen[a.id]; as x) {
                      <label class="feld zeile">
                        <input [name]="'auf-' + a.id" type="checkbox" [(ngModel)]="x.an" />
                        <span translate="no">{{ a.name }}</span>
                        @if (x.an) {
                          <input
                            [name]="'max-' + a.id"
                            type="number"
                            min="0"
                            max="99"
                            [(ngModel)]="x.max"
                            [placeholder]="t('fahrzeug.unbeschraenkt')"
                          />
                        }
                      </label>
                    }
                  }
                  <label class="feld">
                    {{ t('fahrzeug.gesamt_max') }}
                    <input
                      name="gesamtMax"
                      type="number"
                      min="0"
                      max="99"
                      [(ngModel)]="e.gesamtMax"
                      [placeholder]="t('fahrzeug.unbeschraenkt')"
                    />
                  </label>
                </fieldset>
                <div class="knoepfe">
                  <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                    {{ t('allgemein.speichern') }}
                  </button>
                  <button type="button" (click)="artEntwurf.set(null)">
                    {{ t('allgemein.abbrechen') }}
                  </button>
                  @if (e.id) {
                    <button
                      class="gefahr"
                      type="button"
                      [disabled]="aktion.laeuft()"
                      (click)="artLoeschen(e.id)"
                    >
                      {{
                        t(
                          nachfrage() === e.id
                            ? 'allgemein.wirklich_loeschen'
                            : 'allgemein.loeschen'
                        )
                      }}
                    </button>
                  }
                </div>
              </form>
            </sw-karte>
          }
          <div class="tabelle">
            <table class="liste" data-test="arten">
              <tbody>
                @for (a of aktiveArten(); track a.id) {
                  <ng-container *ngTemplateOutlet="artZeile; context: { $implicit: a }" />
                }
              </tbody>
            </table>
          </div>
          <sw-deaktiviert [anzahl]="deaktivierteArten().length" schluessel="fahrzeugarten">
            <div class="tabelle">
              <table class="liste" data-test="arten-deaktiviert">
                <tbody>
                  @for (a of deaktivierteArten(); track a.id) {
                    <ng-container *ngTemplateOutlet="artZeile; context: { $implicit: a }" />
                  }
                </tbody>
              </table>
            </div>
          </sw-deaktiviert>
          <ng-template #artZeile let-a>
            <tr>
              <td>
                <span translate="no">{{ a.name }}</span>
              </td>
              <td>
                @for (x of a.aufnahmen; track x.artId) {
                  <span class="chip" translate="no"
                    >{{ artName(x.artId)
                    }}{{ x.max !== null && x.max !== undefined ? ' ≤ ' + x.max : '' }}</span
                  >
                }
              </td>
              <td>
                <button type="button" (click)="artBearbeiten(a)">
                  {{ t('organisation.bearbeiten') }}
                </button>
              </td>
            </tr>
          </ng-template>
        }
        @case ('einstellungen') {
          @if (einstellungEntwurf(); as e) {
            <sw-karte>
              <form
                swAenderungen
                (ngSubmit)="einstellungenSpeichern(e)"
                data-test="einstellungen-form"
              >
                <label class="feld">
                  {{ t('fahrzeug.standard_uuid') }}
                  <input name="std" [(ngModel)]="e.standardUuid" required translate="no" />
                </label>
                <label class="feld">
                  {{ t('fahrzeug.weitere_uuids') }}
                  <textarea name="weitere" [(ngModel)]="e.weitere" rows="3"></textarea>
                </label>
                <label class="feld">
                  {{ t('fahrzeug.sicht_einsatz') }}
                  <select name="se" [(ngModel)]="e.sichtEinsatz">
                    @for (s of sichtEinsatz; track s) {
                      <option [ngValue]="s">{{ t('fahrzeug.sicht_' + s) }}</option>
                    }
                  </select>
                </label>
                <label class="feld">
                  {{ t('fahrzeug.sicht_ohne') }}
                  <select name="so" [(ngModel)]="e.sichtOhneEinsatz">
                    @for (s of sichtOhne; track s) {
                      <option [ngValue]="s">{{ t('fahrzeug.sicht_' + s) }}</option>
                    }
                  </select>
                </label>
                <label class="feld">
                  {{ t('fahrzeug.blass_min') }}
                  <input name="blass" type="number" min="1" max="1440" [(ngModel)]="e.blassMin" />
                </label>
                <label class="feld">
                  {{ t('fahrzeug.abstand_einsatz') }}
                  <input
                    name="ae"
                    type="number"
                    min="5"
                    max="3600"
                    [(ngModel)]="e.abstandEinsatzS"
                  />
                </label>
                <label class="feld zeile">
                  <input name="aus" type="checkbox" [(ngModel)]="e.ausserhalbErlaubt" />
                  {{ t('fahrzeug.ausserhalb') }}
                </label>
                @if (e.ausserhalbErlaubt) {
                  <label class="feld">
                    {{ t('fahrzeug.abstand_ausserhalb') }}
                    <input
                      name="aa"
                      type="number"
                      min="1"
                      max="1440"
                      [(ngModel)]="e.abstandAusserhalbMin"
                    />
                  </label>
                }
                <label class="feld zeile">
                  <input name="auto" type="checkbox" [(ngModel)]="e.automatik" />
                  {{ t('fahrzeug.automatik') }}
                </label>
                <label class="feld zeile">
                  <input name="pers" type="checkbox" [(ngModel)]="e.personenImFahrzeug" />
                  {{ t('fahrzeug.personen_im_fahrzeug') }}
                </label>
                @if (e.personenImFahrzeug) {
                  <label class="feld">
                    {{ t('fahrzeug.insassen_rssi') }}
                    <input
                      name="rssi"
                      type="number"
                      min="-120"
                      max="0"
                      [(ngModel)]="e.insassenRssi"
                    />
                  </label>
                }
                <label class="feld zeile">
                  <input name="oeff" type="checkbox" [(ngModel)]="e.oeffentlich" />
                  {{ t('fahrzeug.oeffentlich') }}
                </label>
                <div class="knoepfe">
                  <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                    {{ t('allgemein.speichern') }}
                  </button>
                </div>
              </form>
            </sw-karte>
          }
        }
      }
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Fahrzeugverwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;
  protected readonly zahl = zahl;
  protected readonly reiterListe: Reiter[] = ['fahrzeuge', 'arten', 'einstellungen'];
  protected readonly sichtEinsatz = ['alle', 'teilnehmende', 'leitung', 'niemand'];
  protected readonly sichtOhne = ['alle', 'recht', 'niemand'];

  protected readonly reiter = signal<Reiter>('fahrzeuge');
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly fahrzeugEntwurf = signal<FahrzeugEntwurf | null>(null);
  protected readonly artEntwurf = signal<ArtEntwurf | null>(null);
  protected readonly einstellungEntwurf = signal<EinstellungEntwurf | null>(null);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(fahrzeugverwaltungAbfragen, { mandant }),
  });
  protected readonly arten = computed(() => this.daten.value()?.arten ?? []);
  protected readonly fahrzeuge = computed(() => this.daten.value()?.fahrzeuge ?? []);
  protected readonly suche = signal('');
  protected readonly gefilterteFahrzeuge = computed(() =>
    this.fahrzeuge().filter((f) => passt(this.suche(), f.name, f.kuerzel)),
  );
  protected readonly aktiveArten = computed(() => this.arten().filter((a) => a.aktiv));
  protected readonly deaktivierteArten = computed(() => this.arten().filter((a) => !a.aktiv));
  protected readonly einstellungen = computed(() => this.daten.value()?.einstellungen ?? null);

  constructor() {
    effect(() => {
      const e = this.einstellungen();
      this.einstellungEntwurf.set(e ? { ...e, weitere: e.weitereUuids.join('\n') } : null);
    });
  }

  protected artName(id: string): string {
    return this.arten().find((a) => a.id === id)?.name ?? '';
  }

  /** Fahrzeuge, deren Art diese Art aufnimmt (ohne das Fahrzeug selbst). */
  protected traegerFuer(e: FahrzeugEntwurf): FahrzeugDto[] {
    const nehmen = new Set(
      this.arten()
        .filter((a) => a.aufnahmen.some((x) => x.artId === e.artId))
        .map((a) => a.id),
    );
    return this.fahrzeuge().filter((f) => f.id !== e.id && nehmen.has(f.artId));
  }

  protected fahrzeugNeu(): void {
    this.nachfrage.set(null);
    this.fahrzeugEntwurf.set({
      id: null,
      name: '',
      beschreibung: '',
      artId: this.arten().find((a) => a.aktiv)?.id ?? '',
      kuerzel: '',
      farbe: '#1565c0',
      uuid: '',
      major: null,
      minor: null,
      mac: '',
      reihenfolge: 0,
      gesamtMax: null,
      traegerId: null,
      bisherigerTraeger: null,
      breite: null,
      laenge: null,
    });
  }

  protected fahrzeugBearbeiten(f: FahrzeugDto): void {
    this.nachfrage.set(null);
    this.fahrzeugEntwurf.set({
      id: f.id,
      name: f.name,
      beschreibung: f.beschreibung ?? '',
      artId: f.artId,
      kuerzel: f.kuerzel ?? '',
      farbe: f.farbe,
      uuid: f.uuid ?? '',
      major: zahl(f.major),
      minor: zahl(f.minor),
      mac: f.mac ?? '',
      reihenfolge: zahl(f.reihenfolge) ?? 0,
      gesamtMax: zahl(f.gesamtMax),
      traegerId: f.traegerId ?? null,
      bisherigerTraeger: f.traegerId ?? null,
      breite: zahl(f.breite),
      laenge: zahl(f.laenge),
    });
  }

  protected async fahrzeugSpeichern(e: FahrzeugEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      name: e.name.trim(),
      beschreibung: leer(e.beschreibung),
      artId: e.artId,
      kuerzel: leer(e.kuerzel),
      farbe: e.farbe,
      uuid: leer(e.uuid),
      major: e.major ?? null,
      minor: e.minor ?? null,
      mac: leer(e.mac),
      reihenfolge: e.reihenfolge ?? 0,
      gesamtMax: e.gesamtMax ?? null,
    };
    const bisher = this.fahrzeuge().find((f) => f.id === e.id);
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', async () => {
      const f = e.id
        ? await this.api.invoke(fahrzeugAendern, { mandant, id: e.id, body })
        : await this.api.invoke(fahrzeugAnlegen, { mandant, body });
      if (e.id && e.traegerId !== e.bisherigerTraeger) {
        await this.api.invoke(fahrzeugVerladen, {
          mandant,
          id: f.id,
          body: { traegerId: e.traegerId },
        });
      }
      const verschoben =
        e.breite != null &&
        e.laenge != null &&
        (zahl(bisher?.breite) !== e.breite || zahl(bisher?.laenge) !== e.laenge);
      if (e.id && verschoben) {
        await this.api.invoke(fahrzeugStandortSetzen, {
          mandant,
          id: f.id,
          body: { breite: e.breite!, laenge: e.laenge! },
        });
      }
    });
    if (ok) {
      this.fahrzeugEntwurf.set(null);
      this.daten.reload();
    }
  }

  protected async fahrzeugLoeschen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    const ok = await this.aktion.ausfuehren('fahrzeug.geloescht', () =>
      this.api.invoke(fahrzeugLoeschen, { mandant: this.kontext.kennung(), id }),
    );
    if (ok) {
      this.fahrzeugEntwurf.set(null);
      this.daten.reload();
    }
  }

  private aufnahmenVon(a: FahrzeugartDto | null): ArtEntwurf['aufnahmen'] {
    const r: ArtEntwurf['aufnahmen'] = {};
    for (const x of this.arten()) {
      const auf = a?.aufnahmen.find((y) => y.artId === x.id);
      r[x.id] = { an: !!auf, max: zahl(auf?.max) };
    }
    return r;
  }

  protected artNeu(): void {
    this.nachfrage.set(null);
    this.artEntwurf.set({
      id: null,
      name: '',
      symbol: '',
      reihenfolge: this.arten().length + 1,
      aktiv: true,
      nimmtPersonen: true,
      wasserfahrzeug: false,
      gesamtMax: null,
      aufnahmen: this.aufnahmenVon(null),
    });
  }

  protected artBearbeiten(a: FahrzeugartDto): void {
    this.nachfrage.set(null);
    this.artEntwurf.set({
      id: a.id,
      name: a.name,
      symbol: a.symbol ?? '',
      reihenfolge: zahl(a.reihenfolge) ?? 0,
      aktiv: a.aktiv,
      nimmtPersonen: a.nimmtPersonen,
      wasserfahrzeug: a.wasserfahrzeug,
      gesamtMax: zahl(a.gesamtMax),
      aufnahmen: this.aufnahmenVon(a),
    });
  }

  protected async artSpeichern(e: ArtEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      name: e.name.trim(),
      symbol: leer(e.symbol),
      reihenfolge: e.reihenfolge ?? 0,
      aktiv: e.aktiv,
      nimmtPersonen: e.nimmtPersonen,
      wasserfahrzeug: e.wasserfahrzeug,
      gesamtMax: e.gesamtMax ?? null,
      aufnahmen: Object.entries(e.aufnahmen)
        .filter(([, x]) => x.an)
        .map(([artId, x]) => ({ artId, max: x.max ?? null })),
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      e.id
        ? this.api.invoke(fahrzeugartAendern, { mandant, id: e.id, body })
        : this.api.invoke(fahrzeugartAnlegen, { mandant, body }),
    );
    if (ok) {
      this.artEntwurf.set(null);
      this.daten.reload();
    }
  }

  protected async artLoeschen(id: string): Promise<void> {
    // BE-13: mit «Endgültig löschen» samt Fahrzeugen, nach Rückfrage mit den Folgen
    const anzahl = this.fahrzeuge().filter((f) => f.artId === id).length;
    if (anzahl > 0 && this.kontext.darf('purge')) {
      const ja = await rueckfrage(
        this.transloco.translate('fahrzeug.art_endgueltig_frage', { anzahl }),
        this.transloco.translate('allgemein.endgueltig_loeschen'),
        this.transloco.translate('allgemein.abbrechen'),
      );
      if (!ja) {
        return;
      }
    } else if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    const ok = await this.aktion.ausfuehren('fahrzeug.art_geloescht', () =>
      this.api.invoke(fahrzeugartLoeschen, { mandant: this.kontext.kennung(), id }),
    );
    if (ok) {
      this.artEntwurf.set(null);
      this.daten.reload();
    }
  }

  protected async einstellungenSpeichern(e: EinstellungEntwurf): Promise<void> {
    const { weitere, ...rest } = e;
    const body: FahrzeugeinstellungenDto = {
      ...rest,
      standardUuid: e.standardUuid.trim(),
      weitereUuids: weitere
        .split(/[\s,;]+/)
        .map((x) => x.trim())
        .filter((x) => x),
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(fahrzeugeinstellungenAendern, { mandant: this.kontext.kennung(), body }),
    );
    if (ok) {
      this.daten.reload();
    }
  }
}
