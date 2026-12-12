import { NgTemplateOutlet } from '@angular/common';
import { Deaktiviert } from '../../shared/verwaltung/deaktiviert';
import { Ladefehler } from '../../shared/verwaltung/ladefehler';
import { Listenleiste, passt } from '../../shared/verwaltung/listenleiste';
import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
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
import { vorlageExterneAendern } from '../../core/api/generiert/fn/einsatzkonfiguration/vorlage-externe-aendern';
import { vorlageExterneAnlegen } from '../../core/api/generiert/fn/einsatzkonfiguration/vorlage-externe-anlegen';
import { vorlageExterneEntfernen } from '../../core/api/generiert/fn/einsatzkonfiguration/vorlage-externe-entfernen';
import { vorlagenExterneAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/vorlagen-externe-abfragen';
import { VorlageExterneDto } from '../../core/api/generiert/models/vorlage-externe-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';
import { Konfiguration } from './konfiguration';

interface Entwurf {
  id: string | null;
  name: string;
  beschreibung: string;
  spezialrolleId: string | null;
  kuerzel: string;
  farbe: string;
  mitFarbe: boolean;
  breite: number | null;
  laenge: number | null;
  aktiv: boolean;
}

/** Vorlagen für externe Einsatzkräfte (EX-02): Kürzel, Farbe, Spezialrolle und optional fester Standort. */
@Component({
  selector: 'sw-vorlagen-externe',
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
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <sw-listenleiste
        [titel]="t('vorlage.titel')"
        [neuText]="t('vorlage.neu')"
        [anzahl]="(vorlagen.value() ?? []).length"
        [(suche)]="suche"
        test="vorlage-neu"
        (neu)="neu()"
      />
      <sw-ladefehler [fehler]="vorlagen.error()" (erneut)="vorlagen.reload()" />
      <p class="hinweis">{{ t('vorlage.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (vorlagen.error()) {
        <sw-meldung>{{ t(fehler(vorlagen.error())) }}</sw-meldung>
      }
      @if (entwurf(); as e) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="speichern(e)" data-test="vorlage-form">
            <label class="feld">
              {{ t('vorlage.name') }}
              <input name="name" [(ngModel)]="e.name" required maxlength="80" />
            </label>
            <label class="feld">
              {{ t('vorlage.beschreibung') }}
              <textarea name="beschreibung" [(ngModel)]="e.beschreibung" maxlength="500"></textarea>
            </label>
            <label class="feld">
              {{ t('vorlage.spezialrolle') }}
              <select name="rolle" [(ngModel)]="e.spezialrolleId">
                <option [ngValue]="null">{{ t('vorlage.ohne_rolle') }}</option>
                @for (r of spezialrollen(); track r.id) {
                  <option [ngValue]="r.id" translate="no">{{ r.name }}</option>
                }
              </select>
            </label>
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
            <fieldset>
              <legend>{{ t('vorlage.standort') }}</legend>
              <small class="hinweis">{{ t('vorlage.standort_hinweis') }}</small>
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
                  (click)="entfernen(e.id)"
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
      <div class="tabelle">
        <table class="liste" data-test="vorlagen">
          <tbody>
            @for (v of aktive(); track v.id) {
              <ng-container *ngTemplateOutlet="zeile; context: { $implicit: v }" />
            } @empty {
              <tr>
                <td class="hinweis">{{ t('vorlage.keine') }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <sw-deaktiviert [anzahl]="deaktivierte().length" schluessel="vorlagen-externe">
        <div class="tabelle">
          <table class="liste" data-test="vorlagen-deaktiviert">
            <tbody>
              @for (v of deaktivierte(); track v.id) {
                <ng-container *ngTemplateOutlet="zeile; context: { $implicit: v }" />
              }
            </tbody>
          </table>
        </div>
      </sw-deaktiviert>
      <ng-template #zeile let-v>
        <tr>
          <td>
            @if (v.farbe) {
              <span class="punkt" [style.background]="farbe(v.farbe)"></span>
            }
            <span translate="no">{{ v.name }}</span>
            @if (v.kuerzel) {
              <span class="chip" translate="no">{{ v.kuerzel }}</span>
            }
          </td>
          <td translate="no">{{ rollenname(v.spezialrolleId) }}</td>
          <td>
            <button type="button" (click)="bearbeiten(v)">
              {{ t('organisation.bearbeiten') }}
            </button>
          </td>
        </tr>
      </ng-template>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VorlagenExterne {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;

  protected readonly entwurf = signal<Entwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly vorlagen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(vorlagenExterneAbfragen, { mandant }),
  });
  protected readonly suche = signal('');
  private readonly gefiltert = computed(() =>
    (this.vorlagen.value() ?? []).filter((v) => passt(this.suche(), v.name, v.kuerzel)),
  );
  protected readonly aktive = computed(() => this.gefiltert().filter((v) => v.aktiv));
  protected readonly deaktivierte = computed(() => this.gefiltert().filter((v) => !v.aktiv));
  protected readonly spezialrollen = computed(() =>
    (this.konfiguration.daten.value()?.spezialrollen ?? []).filter((r) => r.aktiv),
  );

  protected rollenname(id: string | null | undefined): string {
    return this.konfiguration.daten.value()?.spezialrollen.find((r) => r.id === id)?.name ?? '';
  }

  protected neu(): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      id: null,
      name: '',
      beschreibung: '',
      spezialrolleId: null,
      kuerzel: '',
      farbe: '#1d7fd1',
      mitFarbe: false,
      breite: null,
      laenge: null,
      aktiv: true,
    });
  }

  protected bearbeiten(v: VorlageExterneDto): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      id: v.id,
      name: v.name,
      beschreibung: v.beschreibung ?? '',
      spezialrolleId: v.spezialrolleId ?? null,
      kuerzel: v.kuerzel ?? '',
      farbe: v.farbe ?? '#1d7fd1',
      mitFarbe: !!v.farbe,
      breite: v.breite == null ? null : Number(v.breite),
      laenge: v.laenge == null ? null : Number(v.laenge),
      aktiv: v.aktiv,
    });
  }

  protected async speichern(e: Entwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = {
      name: e.name.trim(),
      beschreibung: leer(e.beschreibung),
      spezialrolleId: e.spezialrolleId,
      kuerzel: leer(e.kuerzel),
      farbe: e.mitFarbe ? e.farbe : null,
      breite: e.breite ?? null,
      laenge: e.laenge ?? null,
      aktiv: e.aktiv,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      e.id
        ? this.api.invoke(vorlageExterneAendern, { mandant, id: e.id, body })
        : this.api.invoke(vorlageExterneAnlegen, { mandant, body }),
    );
    if (ok) {
      this.entwurf.set(null);
      this.vorlagen.reload();
    }
  }

  protected async entfernen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    const ok = await this.aktion.ausfuehren('vorlage.geloescht', () =>
      this.api.invoke(vorlageExterneEntfernen, { mandant: this.kontext.kennung(), id }),
    );
    if (ok) {
      this.entwurf.set(null);
      this.vorlagen.reload();
    }
  }
}
