import { NgTemplateOutlet } from '@angular/common';
import { Deaktiviert } from '../../shared/verwaltung/deaktiviert';
import { AenderungenMelden, rueckfrage } from '../../shared/verwaltung/aenderungen';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { einrueckoptionAendern } from '../../core/api/generiert/fn/einsatzkonfiguration/einrueckoption-aendern';
import { einrueckoptionAnlegen } from '../../core/api/generiert/fn/einsatzkonfiguration/einrueckoption-anlegen';
import { einrueckoptionLoeschen } from '../../core/api/generiert/fn/einsatzkonfiguration/einrueckoption-loeschen';
import { spezialrolleAendern } from '../../core/api/generiert/fn/einsatzkonfiguration/spezialrolle-aendern';
import { spezialrolleAnlegen } from '../../core/api/generiert/fn/einsatzkonfiguration/spezialrolle-anlegen';
import { spezialrolleLoeschen } from '../../core/api/generiert/fn/einsatzkonfiguration/spezialrolle-loeschen';
import { EinrueckoptionDto } from '../../core/api/generiert/models/einrueckoption-dto';
import { SpezialrolleDto } from '../../core/api/generiert/models/spezialrolle-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';
import { KATEGORIEN, Konfiguration } from './konfiguration';

type Option = Omit<EinrueckoptionDto, 'id' | 'code'> & { id: string | null };
type Rolle = Omit<SpezialrolleDto, 'id'> & { id: string | null };

/** Einrückoptionen (EI-05) und Spezialrollen (EI-09, KO-11), je Kategorie. */
@Component({
  selector: 'sw-einsatzkraefte',
  imports: [
    NgTemplateOutlet,
    Deaktiviert,
    AenderungenMelden,
    TranslocoDirective,
    FormsModule,
    Karte,
    Meldung,
  ],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (konfiguration.daten.error()) {
        <sw-meldung>{{ t(fehler(konfiguration.daten.error())) }}</sw-meldung>
      }

      <div class="knoepfe">
        <h2>{{ t('einrueckoption.titel') }}</h2>
        <button type="button" (click)="neueOption()" data-test="einrueckoption-neu">
          {{ t('einrueckoption.neu') }}
        </button>
      </div>
      <p class="hinweis">{{ t('einrueckoption.hinweis') }}</p>
      @if (option(); as o) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="optionSpeichern(o)" data-test="einrueckoption-form">
            <label class="feld">
              {{ t('einrueckoption.name') }}
              <input name="name" [(ngModel)]="o.name" required maxlength="60" />
            </label>
            <label class="feld">
              {{ t('einsatztyp.kategorie') }}
              <select name="kategorie" [(ngModel)]="o.kategorie">
                @for (k of kategorien; track k) {
                  <option [value]="k">{{ t('kategorie.' + k) }}</option>
                }
              </select>
            </label>
            @for (f of optionSchalter; track f) {
              <label class="feld zeile">
                <input type="checkbox" [name]="f" [(ngModel)]="o[f]" />
                {{ t('einrueckoption.' + f) }}
              </label>
            }
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="option.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
      @for (k of kategorien; track k) {
        <h3>{{ t('kategorie.' + k) }}</h3>
        <div class="tabelle">
          <table class="liste" [attr.data-test]="'einrueckoptionen-' + k">
            <tbody>
              @for (o of optionen(k); track o.id) {
                <ng-container *ngTemplateOutlet="optionZeile; context: { $implicit: o }" />
              }
            </tbody>
          </table>
        </div>
        <sw-deaktiviert [anzahl]="optionen(k, false).length" [schluessel]="'einrueckoptionen-' + k">
          <div class="tabelle">
            <table class="liste">
              <tbody>
                @for (o of optionen(k, false); track o.id) {
                  <ng-container *ngTemplateOutlet="optionZeile; context: { $implicit: o }" />
                }
              </tbody>
            </table>
          </div>
        </sw-deaktiviert>
      }

      <div class="knoepfe">
        <h2>{{ t('spezialrolle.titel') }}</h2>
        <button type="button" (click)="neueRolle()" data-test="spezialrolle-neu">
          {{ t('spezialrolle.neu') }}
        </button>
      </div>
      <p class="hinweis">{{ t('spezialrolle.hinweis') }}</p>
      @if (rolle(); as r) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="rolleSpeichern(r)" data-test="spezialrolle-form">
            <label class="feld">
              {{ t('spezialrolle.name') }}
              <input name="name" [(ngModel)]="r.name" required maxlength="60" />
            </label>
            <label class="feld zeile">
              {{ t('spezialrolle.farbe') }}
              <input name="farbe" type="color" [(ngModel)]="r.farbe" />
            </label>
            <label class="feld">
              {{ t('einsatztyp.kategorie') }}
              <select name="kategorie" [(ngModel)]="r.kategorie">
                @for (k of kategorien; track k) {
                  <option [value]="k">{{ t('kategorie.' + k) }}</option>
                }
              </select>
            </label>
            @for (f of rollenSchalter; track f) {
              <label class="feld zeile">
                <input type="checkbox" [name]="f" [(ngModel)]="r[f]" />
                {{ t('spezialrolle.' + f) }}
              </label>
            }
            <div class="knoepfe">
              <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" (click)="rolle.set(null)">
                {{ t('allgemein.abbrechen') }}
              </button>
            </div>
          </form>
        </sw-karte>
      }
      @for (k of kategorien; track k) {
        <h3>{{ t('kategorie.' + k) }}</h3>
        <div class="tabelle">
          <table class="liste" [attr.data-test]="'spezialrollen-' + k">
            <tbody>
              @for (r of rollen(k); track r.id) {
                <ng-container *ngTemplateOutlet="rolleZeile; context: { $implicit: r }" />
              }
            </tbody>
          </table>
        </div>
        <sw-deaktiviert [anzahl]="rollen(k, false).length" [schluessel]="'spezialrollen-' + k">
          <div class="tabelle">
            <table class="liste">
              <tbody>
                @for (r of rollen(k, false); track r.id) {
                  <ng-container *ngTemplateOutlet="rolleZeile; context: { $implicit: r }" />
                }
              </tbody>
            </table>
          </div>
        </sw-deaktiviert>
      }
      <ng-template #optionZeile let-o>
        <tr>
          <td>
            <span translate="no">{{ o.name }}</span>
          </td>
          <td>
            @if (o.standortTeilen) {
              <span class="chip">{{ t('einrueckoption.standortTeilen') }}</span>
            }
            @if (o.leitungsrechte) {
              <span class="chip">{{ t('einrueckoption.leitungsrechte') }}</span>
            }
            @if (!o.zaehlt) {
              <span class="chip">{{ t('einrueckoption.zaehlt_nicht') }}</span>
            }
          </td>
          <td>
            <button type="button" (click)="option.set({ ...o })">
              {{ t('organisation.bearbeiten') }}
            </button>
            @if (!o.aktiv && endgueltig()) {
              <button
                type="button"
                class="gefahr"
                data-test="option-loeschen"
                [disabled]="aktion.laeuft()"
                (click)="optionLoeschen(o)"
              >
                {{ t('allgemein.endgueltig_loeschen') }}
              </button>
            }
          </td>
        </tr>
      </ng-template>
      <ng-template #rolleZeile let-r>
        <tr>
          <td>
            <span class="punkt" [style.background]="farbe(r.farbe)"></span>
            <span translate="no">{{ r.name }}</span>
          </td>
          <td>
            @if (r.leitung) {
              <span class="chip">{{ t('spezialrolle.leitung') }}</span>
            }
            @if (r.posten) {
              <span class="chip">{{ t('spezialrolle.posten') }}</span>
            }
            @if (!r.nachrichtenSenden) {
              <span class="chip">{{ t('spezialrolle.keine_nachrichten') }}</span>
            }
            @if (!r.funkSenden) {
              <span class="chip">{{ t('spezialrolle.kein_funk') }}</span>
            }
          </td>
          <td>
            <button type="button" (click)="rolle.set({ ...r })">
              {{ t('organisation.bearbeiten') }}
            </button>
            @if (!r.aktiv && endgueltig()) {
              <button
                type="button"
                class="gefahr"
                data-test="rolle-loeschen"
                [disabled]="aktion.laeuft()"
                (click)="rolleLoeschen(r)"
              >
                {{ t('allgemein.endgueltig_loeschen') }}
              </button>
            }
          </td>
        </tr>
      </ng-template>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Einsatzkraefte {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly transloco = inject(TranslocoService);
  protected readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;
  protected readonly kategorien = KATEGORIEN;
  protected readonly optionSchalter = [
    'standortTeilen',
    'leitungsrechte',
    'zaehlt',
    'aktiv',
  ] as const;
  protected readonly rollenSchalter = [
    'leitung',
    'posten',
    'nachrichtenSenden',
    'funkSenden',
    'aktiv',
  ] as const;

  /** Spezialrecht «Endgültig löschen» (BE-13). */
  protected readonly endgueltig = computed(() => this.kontext.darf('purge'));
  protected readonly option = signal<Option | null>(null);
  protected readonly rolle = signal<Rolle | null>(null);

  private readonly alleOptionen = computed(
    () => this.konfiguration.daten.value()?.einrueckoptionen ?? [],
  );
  private readonly alleRollen = computed(
    () => this.konfiguration.daten.value()?.spezialrollen ?? [],
  );

  protected optionen(kategorie: string, aktiv = true): EinrueckoptionDto[] {
    return this.alleOptionen().filter((o) => o.kategorie === kategorie && o.aktiv === aktiv);
  }

  protected rollen(kategorie: string, aktiv = true): SpezialrolleDto[] {
    return this.alleRollen().filter((r) => r.kategorie === kategorie && r.aktiv === aktiv);
  }

  protected neueOption(): void {
    this.option.set({
      id: null,
      name: '',
      kategorie: 'Primaer',
      standortTeilen: true,
      leitungsrechte: false,
      zaehlt: true,
      aktiv: true,
    });
  }

  protected neueRolle(): void {
    this.rolle.set({
      id: null,
      name: '',
      farbe: '#1d7fd1',
      kategorie: 'Primaer',
      leitung: false,
      posten: false,
      nachrichtenSenden: true,
      funkSenden: true,
      aktiv: true,
    });
  }

  protected async optionSpeichern(o: Option): Promise<void> {
    const mandant = this.kontext.kennung();
    const { id, ...body } = o;
    body.name = body.name.trim();
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      id
        ? this.api.invoke(einrueckoptionAendern, { mandant, id, body })
        : this.api.invoke(einrueckoptionAnlegen, { mandant, body }),
    );
    if (ok) {
      this.option.set(null);
      this.konfiguration.daten.reload();
    }
  }

  protected async rolleSpeichern(r: Rolle): Promise<void> {
    const mandant = this.kontext.kennung();
    const { id, ...body } = r;
    body.name = body.name.trim();
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      id
        ? this.api.invoke(spezialrolleAendern, { mandant, id, body })
        : this.api.invoke(spezialrolleAnlegen, { mandant, body }),
    );
    if (ok) {
      this.rolle.set(null);
      this.konfiguration.daten.reload();
    }
  }

  protected async optionLoeschen(o: EinrueckoptionDto): Promise<void> {
    if (!(await this.endgueltigFragen(o.name))) {
      return;
    }
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren('allgemein.geloescht', () =>
        this.api.invoke(einrueckoptionLoeschen, { mandant, id: o.id }),
      )
    ) {
      this.konfiguration.daten.reload();
    }
  }

  protected async rolleLoeschen(r: SpezialrolleDto): Promise<void> {
    if (!(await this.endgueltigFragen(r.name))) {
      return;
    }
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren('allgemein.geloescht', () =>
        this.api.invoke(spezialrolleLoeschen, { mandant, id: r.id }),
      )
    ) {
      this.konfiguration.daten.reload();
    }
  }

  private endgueltigFragen(name: string): Promise<boolean> {
    return rueckfrage(
      this.transloco.translate('allgemein.endgueltig_frage', { name }),
      this.transloco.translate('allgemein.endgueltig_loeschen'),
      this.transloco.translate('allgemein.abbrechen'),
    );
  }
}
