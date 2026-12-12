import { NgTemplateOutlet } from '@angular/common';
import { Deaktiviert } from '../../shared/verwaltung/deaktiviert';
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
import { gruppeAendern } from '../../core/api/generiert/fn/verwaltung/gruppe-aendern';
import { gruppeAnlegen } from '../../core/api/generiert/fn/verwaltung/gruppe-anlegen';
import { gruppeEntfernen } from '../../core/api/generiert/fn/verwaltung/gruppe-entfernen';
import { verfuegbarkeitAbfragen } from '../../core/api/generiert/fn/verwaltung/verfuegbarkeit-abfragen';
import { GruppeDto } from '../../core/api/generiert/models/gruppe-dto';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { Name } from './name';
import { OrganisationKontext, farbe } from './organisation-kontext';

interface Entwurf {
  id: string | null;
  name: string;
  farbe: string;
  farbeBeimNamen: boolean;
  aktiv: boolean;
  mitglieder: string[];
}

/** Einsatzgruppen: Name, Farbe, Mitglieder; aktive und deaktivierte getrennt (EI-13, EI-24). */
@Component({
  selector: 'sw-gruppen',
  imports: [
    NgTemplateOutlet,
    Deaktiviert,
    AenderungenMelden,
    TranslocoDirective,
    FormsModule,
    Karte,
    Meldung,
    Name,
  ],
  template: `
    <section *transloco="let t">
      <div class="knoepfe">
        <h2>{{ t('gruppen.titel') }}</h2>
        <button type="button" (click)="neu()" data-test="gruppe-neu">{{ t('gruppen.neu') }}</button>
      </div>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }

      @if (entwurf(); as e) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="speichern()" data-test="gruppe-form">
            <label class="feld">
              {{ t('gruppen.name') }}
              <input name="name" [(ngModel)]="e.name" required maxlength="100" />
            </label>
            <label class="feld zeile">
              {{ t('gruppen.farbe') }}
              <input name="farbe" type="color" [(ngModel)]="e.farbe" />
            </label>
            <label class="feld zeile">
              <input name="farbeBeimNamen" type="checkbox" [(ngModel)]="e.farbeBeimNamen" />
              {{ t('gruppen.farbe_beim_namen') }}
            </label>
            <label class="feld zeile">
              <input name="aktiv" type="checkbox" [(ngModel)]="e.aktiv" />
              {{ t('gruppen.aktiv') }}
            </label>
            <fieldset>
              <legend>{{ t('gruppen.mitglieder') }} ({{ e.mitglieder.length }})</legend>
              <label class="feld">
                <span class="unsichtbar">{{ t('allgemein.suchen') }}</span>
                <input
                  name="filter"
                  type="search"
                  [placeholder]="t('allgemein.suchen')"
                  [ngModel]="filter()"
                  (ngModelChange)="filter.set($event)"
                />
              </label>
              @for (person of personen(); track person.kontoId) {
                <label class="feld zeile">
                  <input
                    type="checkbox"
                    [checked]="e.mitglieder.includes(person.kontoId)"
                    (change)="umschalten(e, person.kontoId, $any($event.target).checked)"
                  />
                  <sw-name [kontoId]="person.kontoId" [name]="person.name" />
                </label>
              }
            </fieldset>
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
        <table class="liste" data-test="gruppen">
          <tbody>
            @for (gruppe of aktive(); track gruppe.id) {
              <ng-container *ngTemplateOutlet="zeile; context: { $implicit: gruppe }" />
            } @empty {
              <tr>
                <td class="hinweis">{{ t('gruppen.keine') }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <sw-deaktiviert [anzahl]="deaktivierte().length" schluessel="gruppen">
        <div class="tabelle">
          <table class="liste" data-test="gruppen-deaktiviert">
            <tbody>
              @for (gruppe of deaktivierte(); track gruppe.id) {
                <ng-container *ngTemplateOutlet="zeile; context: { $implicit: gruppe }" />
              }
            </tbody>
          </table>
        </div>
      </sw-deaktiviert>
      <ng-template #zeile let-gruppe>
        <tr>
          <td>
            <span class="punkt" [style.background]="farbe(gruppe.farbe)"></span>
            <span translate="no">{{ gruppe.name }}</span>
          </td>
          <td>
            <details>
              <summary>
                {{ t('gruppen.anzahl', { anzahl: gruppe.mitglieder.length }) }}
              </summary>
              @for (id of gruppe.mitglieder; track id) {
                <div>
                  <sw-name [kontoId]="id" />
                  @if (deaktiviert().has(id)) {
                    <span class="chip schlecht">{{ t('organisation.status_deaktiviert') }}</span>
                  } @else if (nichtEinsatzfaehig().get(id); as grund) {
                    <span class="chip warnung">{{ t('verfuegbarkeit.grund.' + grund) }}</span>
                  }
                </div>
              }
            </details>
          </td>
          <td>
            <button type="button" (click)="bearbeiten(gruppe)">
              {{ t('organisation.bearbeiten') }}
            </button>
          </td>
        </tr>
      </ng-template>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Gruppen {
  private readonly api = inject(Api);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;

  protected readonly entwurf = signal<Entwurf | null>(null);
  protected readonly filter = signal('');
  protected readonly nachfrage = signal<string | null>(null);

  private readonly alle = computed(() =>
    [...(this.kontext.gruppen.value() ?? [])].sort((a, b) => a.name.localeCompare(b.name)),
  );
  protected readonly aktive = computed(() => this.alle().filter((g) => g.aktiv));
  private readonly darfVerfuegbarkeit = this.kontext.darf('avail');
  /** Stand der Einsatzfähigkeit, nur mit dem Recht «Abwesenheiten verwalten» (EI-21). */
  private readonly verfuegbarkeit = resource({
    params: () => (this.darfVerfuegbarkeit() ? this.kontext.kennung() : undefined),
    loader: ({ params: mandant }) => this.api.invoke(verfuegbarkeitAbfragen, { mandant }),
  });
  protected readonly nichtEinsatzfaehig = computed(
    () =>
      new Map(
        (this.verfuegbarkeit.value()?.staende ?? [])
          .filter((s) => !s.einsatzfaehig)
          .map((s) => [s.kontoId, s.grund ?? 'abwesend']),
      ),
  );
  protected readonly deaktiviert = computed(
    () =>
      new Set(
        (this.kontext.personen.value() ?? [])
          .filter((p) => p.status === 'Deaktiviert')
          .map((p) => p.kontoId),
      ),
  );
  protected readonly deaktivierte = computed(() => this.alle().filter((g) => !g.aktiv));
  protected readonly personen = computed(() => {
    const suche = this.filter().trim().toLowerCase();
    return (this.kontext.personen.value() ?? [])
      .filter((p) => p.status !== 'Deaktiviert')
      .filter((p) => !suche || p.name.toLowerCase().includes(suche));
  });

  protected neu(): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      id: null,
      name: '',
      farbe: '',
      farbeBeimNamen: true,
      aktiv: true,
      mitglieder: [],
    });
  }

  protected bearbeiten(g: GruppeDto): void {
    this.nachfrage.set(null);
    this.entwurf.set({ ...g, mitglieder: [...g.mitglieder] });
  }

  protected umschalten(e: Entwurf, kontoId: string, an: boolean): void {
    e.mitglieder = an ? [...e.mitglieder, kontoId] : e.mitglieder.filter((id) => id !== kontoId);
    this.entwurf.set({ ...e });
  }

  protected async speichern(): Promise<void> {
    const e = this.entwurf();
    if (!e) {
      return;
    }
    const mandant = this.kontext.kennung();
    const body = {
      name: e.name.trim(),
      farbe: e.farbe || null,
      farbeBeimNamen: e.farbeBeimNamen,
      aktiv: e.aktiv,
      mitglieder: e.mitglieder,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      e.id
        ? this.api.invoke(gruppeAendern, { mandant, id: e.id, body })
        : this.api.invoke(gruppeAnlegen, { mandant, body }),
    );
    if (ok) {
      this.entwurf.set(null);
      this.kontext.gruppen.reload();
    }
  }

  protected async entfernen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    const ok = await this.aktion.ausfuehren('gruppen.geloescht', () =>
      this.api.invoke(gruppeEntfernen, { mandant: this.kontext.kennung(), id }),
    );
    if (ok) {
      this.entwurf.set(null);
      this.kontext.gruppen.reload();
    }
  }
}
