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
import { checklisteAendern } from '../../core/api/generiert/fn/checklisten/checkliste-aendern';
import { checklisteAnlegen } from '../../core/api/generiert/fn/checklisten/checkliste-anlegen';
import { checklisteLoeschen } from '../../core/api/generiert/fn/checklisten/checkliste-loeschen';
import { checklistenAbfragen } from '../../core/api/generiert/fn/checklisten/checklisten-abfragen';
import { checklistenEinordnen } from '../../core/api/generiert/fn/checklisten/checklisten-einordnen';
import { fahrzeugartenAuswahl } from '../../core/api/generiert/fn/mittel-verwaltung/fahrzeugarten-auswahl';
import { ChecklisteAnfrage } from '../../core/api/generiert/models/checkliste-anfrage';
import { ChecklisteDto } from '../../core/api/generiert/models/checkliste-dto';
import { SpezialrolleDto } from '../../core/api/generiert/models/spezialrolle-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { Konfiguration, KATEGORIEN } from '../einsatzkonfiguration/konfiguration';
import { OrganisationKontext } from '../organisation/organisation-kontext';

export const PUNKTARTEN = ['haken', 'zahl', 'text'] as const;
export const ZEITPUNKTE = ['annehmen', 'abfahrt', 'ende'] as const;
/** Zeitpunkt der regelmässigen Fahrzeugkontrolle, nur mit Ziel «Fahrzeuge» (CL-04). */
export const PERIODISCH = 'periodisch';
/** Höchstes Intervall in Tagen (wie der Server). */
export const INTERVALL_MAX = 365;
/** Höchstzahl Punkte je Checkliste (wie der Server). */
export const PUNKTE_MAX = 100;

/** Checkliste im Formular; ohne Id = neu. */
export interface ChecklistenEntwurf {
  id: string | null;
  name: string;
  beschreibung: string;
  punkte: { id: string | null; text: string; art: string }[];
  einsatztypen: string[];
  ziel: string;
  rollen: string[];
  zeitpunkt: string;
  aktiv: boolean;
  /** Fahrzeugarten bei Ziel «Fahrzeuge» (CL-03). */
  fahrzeugarten: string[];
  /** Intervall der periodischen Kontrolle in Tagen (CL-04). */
  intervallTage: number | null;
  /** Zuständige Gruppen der periodischen Kontrolle; leer = alle mit «Checklisten verwalten». */
  gruppen: string[];
}

/** Schaltet einen Wert in einer Liste ein oder aus (neue Liste). */
export function umschalten(liste: string[], wert: string): string[] {
  return liste.includes(wert) ? liste.filter((x) => x !== wert) : [...liste, wert];
}

/** Verschiebt ein Element um `richtung` Plätze; ausserhalb der Liste bleibt sie gleich. */
export function verschieben<T>(liste: T[], i: number, richtung: number): T[] {
  const j = i + richtung;
  if (i < 0 || j < 0 || j >= liste.length) return liste;
  const neu = [...liste];
  [neu[i], neu[j]] = [neu[j], neu[i]];
  return neu;
}

/**
 * Spezialrollen zur Auswahl, nach Kategorie gruppiert. Mit gewählten Einsatztypen nur die Kategorien dieser
 * Typen; bereits gewählte Rollen bleiben sichtbar, damit man sie abwählen kann.
 */
export function rollenNachKategorie(
  rollen: SpezialrolleDto[],
  typKategorien: string[] | null,
  gewaehlt: string[],
): { kategorie: string; rollen: SpezialrolleDto[] }[] {
  return KATEGORIEN.map((kategorie) => ({
    kategorie,
    rollen: rollen.filter(
      (r) =>
        r.kategorie === kategorie &&
        ((r.aktiv && (!typKategorien || typKategorien.includes(kategorie))) ||
          gewaehlt.includes(r.id)),
    ),
  })).filter((g) => g.rollen.length > 0);
}

/** Anfrage an den Server aus dem Formular; leere Punkte fallen weg. */
export function anfrage(f: ChecklistenEntwurf): ChecklisteAnfrage {
  const periodisch = f.ziel === 'fahrzeuge' && f.zeitpunkt === PERIODISCH;
  return {
    name: f.name.trim(),
    beschreibung: leer(f.beschreibung),
    punkte: f.punkte
      .filter((p) => p.text.trim())
      .map((p) => ({ id: p.id, text: p.text.trim(), art: p.art })),
    einsatztypen: f.einsatztypen,
    ziel: f.ziel,
    rollen: f.ziel === 'rollen' ? f.rollen : [],
    zeitpunkt: f.zeitpunkt === PERIODISCH && !periodisch ? ZEITPUNKTE[0] : f.zeitpunkt,
    aktiv: f.aktiv,
    fahrzeugarten: f.ziel === 'fahrzeuge' ? f.fahrzeugarten : [],
    intervallTage: periodisch ? f.intervallTage : null,
    gruppen: periodisch ? f.gruppen : [],
  };
}

/**
 * Verwaltung «Checklisten» mit dem Recht «Checklisten verwalten» (CL-01 bis CL-05): Vorlagen mit Punkten,
 * Einsatztypen, Zielgruppe (alle, Spezialrollen oder Fahrzeugarten), Zeitpunkt bzw. Intervall und Reihenfolge.
 */
@Component({
  selector: 'sw-checklisten-verwaltung',
  imports: [AenderungenMelden, Zahlbereich, TranslocoDirective, FormsModule, Karte, Meldung],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <h2>{{ t('checklisten.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (listen.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }

      <sw-karte [titel]="t('checklisten.vorlagen')">
        <table class="tabelle" data-test="checklisten">
          <tbody>
            @for (c of listen.value() ?? []; track c.id; let i = $index) {
              <tr>
                <td>
                  <b translate="no">{{ c.name }}</b>
                  @if (!c.aktiv) {
                    <span class="chip">{{ t('allgemein.inaktiv') }}</span>
                  }
                  <br />
                  <small>
                    {{ t('checklisten.zeitpunkt.' + c.zeitpunkt) }}
                    @if (c.intervallTage) {
                      ({{ t('checklisten.alle_tage', { anzahl: c.intervallTage }) }})
                    }
                    ·
                    {{ t('checklisten.punkte_anzahl', { anzahl: c.punkte.length }) }} ·
                    {{ t('checklisten.ausgefuellt', { anzahl: c.ausgefuellt }) }}
                  </small>
                </td>
                <td class="knoepfe">
                  <button
                    type="button"
                    [attr.aria-label]="t('checklisten.hoch')"
                    (click)="schieben(i, -1)"
                  >
                    ↑
                  </button>
                  <button
                    type="button"
                    [attr.aria-label]="t('checklisten.runter')"
                    (click)="schieben(i, 1)"
                  >
                    ↓
                  </button>
                  <button type="button" (click)="bearbeiten(c)">
                    {{ t('allgemein.bearbeiten') }}
                  </button>
                  <button type="button" class="gefahr" (click)="loeschen(c)">
                    {{
                      t(nachfrage() === c.id ? 'allgemein.wirklich_loeschen' : 'allgemein.loeschen')
                    }}
                  </button>
                </td>
              </tr>
            } @empty {
              <tr>
                <td class="hinweis">{{ t('checklisten.keine') }}</td>
              </tr>
            }
          </tbody>
        </table>
        <button type="button" data-test="neue-checkliste" (click)="neu()">
          {{ t('checklisten.neu') }}
        </button>
      </sw-karte>

      @if (entwurf(); as f) {
        <sw-karte [titel]="t(f.id ? 'checklisten.bearbeiten' : 'checklisten.neu')">
          <form swAenderungen (ngSubmit)="speichern(f)" data-test="checklisten-form">
            <label class="feld">
              {{ t('checklisten.name') }}
              <input name="name" required maxlength="80" [(ngModel)]="f.name" />
            </label>
            <label class="feld">
              {{ t('checklisten.beschreibung') }}
              <textarea name="beschreibung" maxlength="500" [(ngModel)]="f.beschreibung"></textarea>
            </label>
            <label class="feld">
              {{ t('checklisten.zeitpunkt_feld') }}
              <select name="zeitpunkt" [(ngModel)]="f.zeitpunkt">
                @for (z of zeitpunkte; track z) {
                  <option [value]="z">{{ t('checklisten.zeitpunkt.' + z) }}</option>
                }
                @if (f.ziel === 'fahrzeuge') {
                  <option [value]="periodisch">{{ t('checklisten.zeitpunkt.periodisch') }}</option>
                }
              </select>
            </label>
            @if (f.ziel === 'fahrzeuge' && f.zeitpunkt === periodisch) {
              <label class="feld">
                {{ t('checklisten.intervall') }}
                <input
                  name="intervall"
                  type="number"
                  min="1"
                  [max]="intervallMax"
                  required
                  data-test="intervall"
                  [(ngModel)]="f.intervallTage"
                />
              </label>
              <fieldset data-test="gruppen">
                <legend>{{ t('checklisten.zustaendig') }}</legend>
                <p class="hinweis">{{ t('checklisten.zustaendig_hinweis') }}</p>
                @for (g of gruppen(); track g.id) {
                  <label>
                    <input
                      type="checkbox"
                      [checked]="f.gruppen.includes(g.id)"
                      (change)="f.gruppen = umschalten(f.gruppen, g.id)"
                    />
                    <span translate="no">{{ g.name }}</span>
                  </label>
                }
              </fieldset>
            }

            <fieldset>
              <legend>{{ t('checklisten.einsatztypen') }}</legend>
              <p class="hinweis">{{ t('checklisten.einsatztypen_hinweis') }}</p>
              @for (typ of typen(); track typ.id) {
                <label>
                  <input
                    type="checkbox"
                    [checked]="f.einsatztypen.includes(typ.id)"
                    (change)="typUmschalten(f, typ.id)"
                  />
                  <span translate="no">{{ typ.name }}</span>
                </label>
              }
            </fieldset>

            <fieldset>
              <legend>{{ t('checklisten.gilt_fuer') }}</legend>
              <label>
                <input type="radio" name="ziel" value="alle" [(ngModel)]="f.ziel" />
                {{ t('checklisten.ziel.alle') }}
              </label>
              <label>
                <input type="radio" name="ziel" value="rollen" [(ngModel)]="f.ziel" />
                {{ t('checklisten.ziel.rollen') }}
              </label>
              <label>
                <input
                  type="radio"
                  name="ziel"
                  value="fahrzeuge"
                  data-test="ziel-fahrzeuge"
                  [(ngModel)]="f.ziel"
                />
                {{ t('checklisten.ziel.fahrzeuge') }}
              </label>
              @if (f.ziel === 'fahrzeuge') {
                <p class="hinweis">{{ t('checklisten.fahrzeugarten_hinweis') }}</p>
                @for (a of fahrzeugarten.value() ?? []; track a.id) {
                  @if (a.aktiv || f.fahrzeugarten.includes(a.id)) {
                    <label>
                      <input
                        type="checkbox"
                        [checked]="f.fahrzeugarten.includes(a.id)"
                        (change)="f.fahrzeugarten = umschalten(f.fahrzeugarten, a.id)"
                      />
                      <span translate="no">{{ a.name }}</span>
                    </label>
                  }
                } @empty {
                  <p class="hinweis">{{ t('checklisten.keine_fahrzeugarten') }}</p>
                }
              }
              @if (f.ziel === 'rollen') {
                @for (g of rollenGruppen(); track g.kategorie) {
                  <p>
                    <b>{{ t('kategorie.' + g.kategorie) }}</b>
                  </p>
                  @for (r of g.rollen; track r.id) {
                    <label>
                      <input
                        type="checkbox"
                        [checked]="f.rollen.includes(r.id)"
                        (change)="rolleUmschalten(f, r.id)"
                      />
                      <span translate="no">{{ r.name }}</span>
                    </label>
                  }
                } @empty {
                  <p class="hinweis">{{ t('checklisten.keine_rollen') }}</p>
                }
              }
            </fieldset>

            <fieldset data-test="punkte">
              <legend>{{ t('checklisten.punkte') }}</legend>
              @for (p of f.punkte; track $index; let i = $index) {
                <div class="punkt">
                  <input
                    [name]="'punkt' + i"
                    maxlength="200"
                    [attr.aria-label]="t('checklisten.punkt')"
                    [(ngModel)]="p.text"
                  />
                  <select
                    [name]="'art' + i"
                    [attr.aria-label]="t('checklisten.art')"
                    [(ngModel)]="p.art"
                  >
                    @for (a of arten; track a) {
                      <option [value]="a">{{ t('checklisten.art_' + a) }}</option>
                    }
                  </select>
                  <button
                    type="button"
                    [attr.aria-label]="t('checklisten.hoch')"
                    (click)="punktSchieben(f, i, -1)"
                  >
                    ↑
                  </button>
                  <button
                    type="button"
                    [attr.aria-label]="t('checklisten.runter')"
                    (click)="punktSchieben(f, i, 1)"
                  >
                    ↓
                  </button>
                  <button
                    type="button"
                    [attr.aria-label]="t('allgemein.entfernen')"
                    (click)="punktEntfernen(f, i)"
                  >
                    ✕
                  </button>
                </div>
              }
              @if (f.punkte.length < punkteMax) {
                <button type="button" data-test="punkt-neu" (click)="punktNeu(f)">
                  {{ t('checklisten.punkt_neu') }}
                </button>
              }
            </fieldset>

            <label>
              <input type="checkbox" name="aktiv" [(ngModel)]="f.aktiv" />
              {{ t('allgemein.aktiv') }}
            </label>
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
    </section>
  `,
  styles: `
    fieldset label {
      display: block;
    }
    .punkt {
      display: flex;
      gap: 0.3rem;
      margin-bottom: 0.3rem;
    }
    .punkt input {
      flex: 1;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChecklistenVerwaltung {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly arten = PUNKTARTEN;
  protected readonly zeitpunkte = ZEITPUNKTE;
  protected readonly punkteMax = PUNKTE_MAX;
  protected readonly periodisch = PERIODISCH;
  protected readonly intervallMax = INTERVALL_MAX;
  protected readonly umschalten = umschalten;
  protected readonly gruppen = computed(() =>
    (this.kontext.gruppen.value() ?? []).filter(
      (g) => g.aktiv || this.entwurf()?.gruppen.includes(g.id),
    ),
  );
  protected readonly entwurf = signal<ChecklistenEntwurf | null>(null);
  protected readonly nachfrage = signal<string | null>(null);
  /** Zähler, damit die Rollenauswahl nach Änderungen am Entwurf neu rechnet. */
  private readonly stand = signal(0);

  protected readonly listen = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(checklistenAbfragen, { mandant }),
  });

  /** Fahrzeugarten für das Ziel «Fahrzeuge»; ohne Fahrzeugmodul bleibt die Liste leer. */
  protected readonly fahrzeugarten = resource({
    params: () => (this.entwurf() ? this.kontext.kennung() || undefined : undefined),
    loader: ({ params: mandant }) =>
      this.api.invoke(fahrzeugartenAuswahl, { mandant }).catch(() => []),
  });

  protected readonly typen = computed(() =>
    (this.konfiguration.daten.value()?.einsatztypen ?? []).filter(
      (t) => t.aktiv || this.entwurf()?.einsatztypen.includes(t.id),
    ),
  );

  protected readonly rollenGruppen = computed(() => {
    this.stand();
    const f = this.entwurf();
    const k = this.konfiguration.daten.value();
    if (!f || !k) return [];
    const kategorien = f.einsatztypen.length
      ? k.einsatztypen.filter((t) => f.einsatztypen.includes(t.id)).map((t) => t.kategorie)
      : null;
    return rollenNachKategorie(k.spezialrollen, kategorien, f.rollen);
  });

  protected neu(): void {
    this.entwurf.set({
      id: null,
      name: '',
      beschreibung: '',
      punkte: [{ id: null, text: '', art: 'haken' }],
      einsatztypen: [],
      ziel: 'alle',
      rollen: [],
      zeitpunkt: 'annehmen',
      aktiv: true,
      fahrzeugarten: [],
      intervallTage: null,
      gruppen: [],
    });
  }

  protected bearbeiten(c: ChecklisteDto): void {
    this.entwurf.set({
      id: c.id,
      name: c.name,
      beschreibung: c.beschreibung ?? '',
      punkte: c.punkte.map((p) => ({ id: p.id ?? null, text: p.text, art: p.art })),
      einsatztypen: [...c.einsatztypen],
      ziel: c.ziel,
      rollen: [...c.rollen],
      zeitpunkt: c.zeitpunkt,
      aktiv: c.aktiv,
      fahrzeugarten: [...(c.fahrzeugarten ?? [])],
      intervallTage: c.intervallTage == null ? null : Number(c.intervallTage),
      gruppen: [...(c.gruppen ?? [])],
    });
  }

  protected typUmschalten(f: ChecklistenEntwurf, id: string): void {
    f.einsatztypen = umschalten(f.einsatztypen, id);
    this.stand.update((x) => x + 1);
  }

  protected rolleUmschalten(f: ChecklistenEntwurf, id: string): void {
    f.rollen = umschalten(f.rollen, id);
    this.stand.update((x) => x + 1);
  }

  protected punktNeu(f: ChecklistenEntwurf): void {
    f.punkte = [...f.punkte, { id: null, text: '', art: 'haken' }];
  }

  protected punktEntfernen(f: ChecklistenEntwurf, i: number): void {
    f.punkte = f.punkte.filter((_, k) => k !== i);
  }

  protected punktSchieben(f: ChecklistenEntwurf, i: number, richtung: number): void {
    f.punkte = verschieben(f.punkte, i, richtung);
  }

  protected async speichern(f: ChecklistenEntwurf): Promise<void> {
    const mandant = this.kontext.kennung();
    const body = anfrage(f);
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        f.id
          ? this.api.invoke(checklisteAendern, { mandant, id: f.id, body })
          : this.api.invoke(checklisteAnlegen, { mandant, body }),
      )
    ) {
      this.entwurf.set(null);
      this.listen.reload();
    }
  }

  protected async schieben(i: number, richtung: number): Promise<void> {
    const alt = this.listen.value() ?? [];
    const neu = verschieben(alt, i, richtung);
    if (neu === alt) return;
    if (
      await this.aktion.ausfuehren(null, () =>
        this.api.invoke(checklistenEinordnen, {
          mandant: this.kontext.kennung(),
          body: { ids: neu.map((c) => c.id) },
        }),
      )
    ) {
      this.listen.reload();
    }
  }

  /** Zweiter Klick löscht; Vorlagen mit ausgefüllten Listen deaktiviert der Server nur. */
  protected async loeschen(c: ChecklisteDto): Promise<void> {
    if (this.nachfrage() !== c.id) {
      this.nachfrage.set(c.id);
      return;
    }
    this.nachfrage.set(null);
    if (
      await this.aktion.ausfuehren(
        Number(c.ausgefuellt) > 0 ? 'checklisten.deaktiviert' : 'checklisten.geloescht',
        () => this.api.invoke(checklisteLoeschen, { mandant: this.kontext.kennung(), id: c.id }),
      )
    ) {
      this.listen.reload();
    }
  }
}
