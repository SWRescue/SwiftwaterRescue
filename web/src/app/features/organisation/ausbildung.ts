import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { ausbildungEntfernen } from '../../core/api/generiert/fn/verwaltung/ausbildung-entfernen';
import { ausbildungErfassen } from '../../core/api/generiert/fn/verwaltung/ausbildung-erfassen';
import { ausbildungUebersichtAbfragen } from '../../core/api/generiert/fn/verwaltung/ausbildung-uebersicht-abfragen';
import { faehigkeitAendern } from '../../core/api/generiert/fn/verwaltung/faehigkeit-aendern';
import { faehigkeitAnlegen } from '../../core/api/generiert/fn/verwaltung/faehigkeit-anlegen';
import { faehigkeitEntfernen } from '../../core/api/generiert/fn/verwaltung/faehigkeit-entfernen';
import { FaehigkeitDto } from '../../core/api/generiert/models/faehigkeit-dto';
import { FaehigkeitSpeichernAnfrage } from '../../core/api/generiert/models/faehigkeit-speichern-anfrage';
import { PersonAusbildungDto } from '../../core/api/generiert/models/person-ausbildung-dto';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { StandChip } from './ausbildung-stand';
import { Name } from './name';
import { OrganisationKontext } from './organisation-kontext';

type Entwurf = FaehigkeitSpeichernAnfrage & { id: string | null };

const HANDLUNGSBEDARF = ['abgelaufen', 'laeuft_bald_ab', 'fehlt'];

/** Ausbildung (AU-01 bis AU-05): Übersicht Personen × Fähigkeiten, Einträge je Person, Katalog. */
@Component({
  selector: 'sw-ausbildung',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
    Name,
    StandChip,
  ],
  template: `
    <section *transloco="let t">
      <div class="knoepfe">
        <h2>{{ t('ausbildung.titel') }}</h2>
        <button type="button" (click)="katalogOffen.set(!katalogOffen())" data-test="katalog">
          {{ t('ausbildung.katalog') }}
        </button>
        <button type="button" (click)="csv()">{{ t('ausbildung.csv') }}</button>
      </div>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }

      @if (katalogOffen()) {
        <sw-karte [titel]="t('ausbildung.katalog')">
          @for (f of faehigkeiten(); track f.id) {
            <p>
              <span translate="no" [class.hinweis]="!f.aktiv">{{ f.name }}</span>
              @if (f.kategorie) {
                <span class="hinweis" translate="no"> · {{ f.kategorie }}</span>
              }
              @if (!f.aktiv) {
                <span class="chip">{{ t('ausbildung.inaktiv') }}</span>
              }
              <button type="button" (click)="bearbeiten(f)">
                {{ t('organisation.bearbeiten') }}
              </button>
            </p>
          }
          <button type="button" (click)="neu()" data-test="faehigkeit-neu">
            {{ t('ausbildung.faehigkeit_neu') }}
          </button>
        </sw-karte>
      }

      @if (entwurf(); as e) {
        <sw-karte>
          <form swAenderungen (ngSubmit)="speichern()" data-test="faehigkeit-form">
            <label class="feld"
              >{{ t('ausbildung.name')
              }}<input name="name" [(ngModel)]="e.name" required maxlength="100"
            /></label>
            <label class="feld"
              >{{ t('ausbildung.kategorie')
              }}<input name="kategorie" [(ngModel)]="e.kategorie" maxlength="100"
            /></label>
            <label class="feld"
              >{{ t('ausbildung.beschreibung')
              }}<textarea
                name="beschreibung"
                [(ngModel)]="e.beschreibung"
                maxlength="1000"
              ></textarea>
            </label>
            <label class="feld"
              >{{ t('ausbildung.reihenfolge')
              }}<input name="reihenfolge" type="number" [(ngModel)]="e.reihenfolge"
            /></label>
            <label class="feld">
              {{ t('ausbildung.gueltigkeit') }}
              <select name="gueltigkeit" [(ngModel)]="e.gueltigkeit">
                <option value="unbegrenzt">{{ t('ausbildung.gueltigkeit_unbegrenzt') }}</option>
                <option value="monate">{{ t('ausbildung.gueltigkeit_monate') }}</option>
                <option value="jahresende">{{ t('ausbildung.gueltigkeit_jahresende') }}</option>
              </select>
            </label>
            @if (e.gueltigkeit !== 'unbegrenzt') {
              <label class="feld">
                {{
                  t(
                    e.gueltigkeit === 'monate'
                      ? 'ausbildung.anzahl_monate'
                      : 'ausbildung.folgejahre'
                  )
                }}
                <input name="wert" type="number" min="0" [(ngModel)]="e.gueltigkeitWert" />
              </label>
              <label class="feld"
                >{{ t('ausbildung.vorwarnung')
                }}<input name="vorwarnung" type="number" min="0" [(ngModel)]="e.vorwarnungTage"
              /></label>
            }
            <fieldset>
              <legend>{{ t('ausbildung.gilt_fuer') }}</legend>
              <p class="hinweis">{{ t('ausbildung.gilt_fuer_erklaerung') }}</p>
              @for (g of gruppen(); track g.id) {
                <label class="feld zeile">
                  <input
                    type="checkbox"
                    [checked]="e.giltFuerGruppen?.includes(g.id)"
                    (change)="liste(e, 'giltFuerGruppen', g.id, $any($event.target).checked)"
                  />
                  <span translate="no">{{ g.name }}</span>
                </label>
              }
            </fieldset>
            <label class="feld">
              {{ t('ausbildung.pflicht') }}
              <select name="pflicht" [(ngModel)]="e.pflicht">
                <option value="nein">{{ t('ausbildung.pflicht_nein') }}</option>
                <option value="alle">{{ t('ausbildung.pflicht_alle') }}</option>
                <option value="gruppen">{{ t('ausbildung.pflicht_gruppen') }}</option>
              </select>
            </label>
            @if (e.pflicht === 'gruppen') {
              <fieldset>
                <legend>{{ t('ausbildung.pflicht_gruppen') }}</legend>
                @for (g of gruppen(); track g.id) {
                  <label class="feld zeile">
                    <input
                      type="checkbox"
                      [checked]="e.pflichtGruppen?.includes(g.id)"
                      (change)="liste(e, 'pflichtGruppen', g.id, $any($event.target).checked)"
                    />
                    <span translate="no">{{ g.name }}</span>
                  </label>
                }
              </fieldset>
            }
            <label class="feld zeile"
              ><input name="selbst" type="checkbox" [(ngModel)]="e.selbstErfassbar" />{{
                t('ausbildung.selbst_erfassbar')
              }}</label
            >
            <label class="feld zeile"
              ><input name="aktiv" type="checkbox" [(ngModel)]="e.aktiv" />{{
                t('ausbildung.aktiv')
              }}</label
            >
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

      <div class="knoepfe">
        <label class="feld">
          <span class="unsichtbar">{{ t('allgemein.suchen') }}</span>
          <input
            type="search"
            [placeholder]="t('allgemein.suchen')"
            [ngModel]="suche()"
            (ngModelChange)="suche.set($event)"
          />
        </label>
        <label class="feld">
          <span class="unsichtbar">{{ t('gruppen.titel') }}</span>
          <select [ngModel]="gruppe()" (ngModelChange)="gruppe.set($event)">
            <option value="">{{ t('ausbildung.alle_gruppen') }}</option>
            @for (g of gruppen(); track g.id) {
              <option [value]="g.id" translate="no">{{ g.name }}</option>
            }
          </select>
        </label>
        <label class="feld zeile">
          <input type="checkbox" [ngModel]="nurBedarf()" (ngModelChange)="nurBedarf.set($event)" />
          {{ t('ausbildung.nur_handlungsbedarf') }}
        </label>
      </div>

      <div class="tabelle">
        <table class="liste" data-test="ausbildung">
          <thead>
            <tr>
              <th>{{ t('konto.name') }}</th>
              @for (f of aktive(); track f.id) {
                <th translate="no">{{ f.name }}</th>
              }
            </tr>
          </thead>
          <tbody>
            @for (p of personen(); track p.kontoId) {
              <tr>
                <td>
                  <button
                    type="button"
                    class="link"
                    (click)="person.set(person() === p.kontoId ? null : p.kontoId)"
                  >
                    <sw-name [kontoId]="p.kontoId" />
                  </button>
                </td>
                @for (f of aktive(); track f.id) {
                  @let s = stand(p, f.id);
                  <td>
                    @if (s) {
                      <sw-ausbildung-stand [stand]="s" />
                    }
                  </td>
                }
              </tr>
              @if (person() === p.kontoId) {
                <tr>
                  <td [attr.colspan]="aktive().length + 1" data-test="person-ausbildung">
                    @for (e of p.eintraege; track e.id) {
                      <div>
                        <span translate="no">{{ faehigkeitName(e.faehigkeitId) }}</span>:
                        {{ e.datum | date: 'dd.MM.yyyy' }}
                        @if (e.bemerkung) {
                          <span class="hinweis" translate="no">· {{ e.bemerkung }}</span>
                        }
                        <button
                          type="button"
                          [disabled]="aktion.laeuft()"
                          (click)="eintragEntfernen(p.kontoId, e.id)"
                        >
                          {{ t('allgemein.loeschen') }}
                        </button>
                      </div>
                    }
                    <form swAenderungen class="knoepfe" (ngSubmit)="erfassen(p.kontoId)">
                      <label class="feld">
                        {{ t('ausbildung.faehigkeit') }}
                        <select name="f" [(ngModel)]="neueFaehigkeit" required>
                          @for (f of aktive(); track f.id) {
                            <option [value]="f.id" translate="no">{{ f.name }}</option>
                          }
                        </select>
                      </label>
                      <label class="feld"
                        >{{ t('ausbildung.datum')
                        }}<input name="d" type="date" [(ngModel)]="neuesDatum" required
                      /></label>
                      <label class="feld"
                        >{{ t('verfuegbarkeit.bemerkung')
                        }}<input name="b" [(ngModel)]="neueBemerkung" maxlength="500"
                      /></label>
                      <button type="submit" [disabled]="aktion.laeuft()">
                        {{ t('ausbildung.erfassen') }}
                      </button>
                    </form>
                  </td>
                </tr>
              }
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Ausbildung {
  private readonly api = inject(Api);
  private readonly transloco = inject(TranslocoService);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(ausbildungUebersichtAbfragen, { mandant }),
  });

  protected readonly katalogOffen = signal(false);
  protected readonly entwurf = signal<Entwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  protected readonly suche = signal('');
  protected readonly gruppe = signal('');
  protected readonly nurBedarf = signal(false);
  protected readonly person = signal<string | null>(null);
  protected readonly neueFaehigkeit = signal('');
  protected readonly neuesDatum = signal(new Date().toISOString().slice(0, 10));
  protected readonly neueBemerkung = signal('');

  protected readonly gruppen = computed(() =>
    (this.kontext.gruppen.value() ?? []).filter((g) => g.aktiv),
  );
  protected readonly faehigkeiten = computed(() => this.daten.value()?.faehigkeiten ?? []);
  protected readonly aktive = computed(() => this.faehigkeiten().filter((f) => f.aktiv));

  protected readonly personen = computed(() => {
    const namen = this.kontext.namen();
    const suche = this.suche().trim().toLowerCase();
    const gruppe = this.kontext.gruppen.value()?.find((g) => g.id === this.gruppe());
    return (this.daten.value()?.personen ?? [])
      .filter((p) => !suche || (namen.get(p.kontoId) ?? '').toLowerCase().includes(suche))
      .filter((p) => !gruppe || gruppe.mitglieder.includes(p.kontoId))
      .filter((p) => !this.nurBedarf() || p.staende.some((s) => HANDLUNGSBEDARF.includes(s.stand)))
      .sort((a, b) => (namen.get(a.kontoId) ?? '').localeCompare(namen.get(b.kontoId) ?? ''));
  });

  protected stand(p: PersonAusbildungDto, faehigkeitId: string) {
    return p.staende.find((s) => s.faehigkeitId === faehigkeitId);
  }

  protected faehigkeitName(id: string): string {
    return this.faehigkeiten().find((f) => f.id === id)?.name ?? '–';
  }

  protected neu(): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      id: null,
      name: '',
      kategorie: null,
      beschreibung: null,
      reihenfolge: 0,
      gueltigkeit: 'unbegrenzt',
      gueltigkeitWert: 12,
      vorwarnungTage: 30,
      giltFuerGruppen: [],
      pflicht: 'nein',
      pflichtGruppen: [],
      selbstErfassbar: false,
      aktiv: true,
    });
  }

  protected bearbeiten(f: FaehigkeitDto): void {
    this.nachfrage.set(null);
    this.entwurf.set({
      ...f,
      reihenfolge: Number(f.reihenfolge),
      gueltigkeitWert: Number(f.gueltigkeitWert),
      vorwarnungTage: Number(f.vorwarnungTage),
      giltFuerGruppen: [...f.giltFuerGruppen],
      pflichtGruppen: [...f.pflichtGruppen],
    });
  }

  protected liste(
    e: Entwurf,
    feld: 'giltFuerGruppen' | 'pflichtGruppen',
    id: string,
    an: boolean,
  ): void {
    const alt = e[feld] ?? [];
    e[feld] = an ? [...alt, id] : alt.filter((x) => x !== id);
  }

  protected async speichern(): Promise<void> {
    const e = this.entwurf();
    if (!e) {
      return;
    }
    const { id, ...rest } = e;
    const body: FaehigkeitSpeichernAnfrage = {
      ...rest,
      kategorie: leer(rest.kategorie),
      beschreibung: leer(rest.beschreibung),
      reihenfolge: Number(rest.reihenfolge) || 0,
      gueltigkeitWert: Number(rest.gueltigkeitWert) || 0,
      vorwarnungTage: Number(rest.vorwarnungTage) || 0,
    };
    const mandant = this.kontext.kennung();
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        id
          ? this.api.invoke(faehigkeitAendern, { mandant, id, body })
          : this.api.invoke(faehigkeitAnlegen, { mandant, body }),
      )
    ) {
      this.entwurf.set(null);
      this.daten.reload();
    }
  }

  protected async entfernen(id: string): Promise<void> {
    if (this.nachfrage() !== id) {
      this.nachfrage.set(id);
      return;
    }
    await this.aktion.ausfuehren(null, async () => {
      const r = await this.api.invoke(faehigkeitEntfernen, { mandant: this.kontext.kennung(), id });
      this.aktion.meldung.set({ text: 'ausbildung.faehigkeit_' + r.ergebnis, fehler: false });
      this.entwurf.set(null);
      this.daten.reload();
    });
  }

  protected async erfassen(kontoId: string): Promise<void> {
    const faehigkeitId = this.neueFaehigkeit() || this.aktive()[0]?.id;
    if (!faehigkeitId) {
      return;
    }
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(ausbildungErfassen, {
          mandant: this.kontext.kennung(),
          kontoId,
          body: { faehigkeitId, datum: this.neuesDatum(), bemerkung: leer(this.neueBemerkung()) },
        }),
      )
    ) {
      this.neueBemerkung.set('');
      this.daten.reload();
    }
  }

  protected async eintragEntfernen(kontoId: string, id: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('ausbildung.entfernt', () =>
        this.api.invoke(ausbildungEntfernen, { mandant: this.kontext.kennung(), kontoId, id }),
      )
    ) {
      this.daten.reload();
    }
  }

  /** Übersicht als CSV (Semikolon, für Excel in der Schweiz). */
  protected csv(): void {
    const t = (k: string) => this.transloco.translate(k);
    const feld = (w: string) => `"${w.replaceAll('"', '""')}"`;
    const kopf = [t('konto.name'), ...this.aktive().map((f) => f.name)];
    const zeilen = this.personen().map((p) => [
      this.kontext.namen().get(p.kontoId) ?? '',
      ...this.aktive().map((f) => {
        const s = this.stand(p, f.id);
        return s ? `${t('ausbildung.stand.' + s.stand)}${s.ablauf ? ' ' + s.ablauf : ''}` : '';
      }),
    ]);
    const text = '﻿' + [kopf, ...zeilen].map((z) => z.map(feld).join(';')).join('\r\n');
    const url = URL.createObjectURL(new Blob([text], { type: 'text/csv;charset=utf-8' }));
    const a = document.createElement('a');
    a.href = url;
    a.download = 'ausbildung.csv';
    a.click();
    URL.revokeObjectURL(url);
  }
}
