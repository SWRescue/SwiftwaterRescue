import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { FesterStandortDto } from '../../core/api/generiert/models/fester-standort-dto';
import { MarkierungDto } from '../../core/api/generiert/models/markierung-dto';
import { LL } from '../lage/geo';
import { Standortabschnitt, zugeklappt, zuklappenMerken } from './markierungsliste';

/** PLS-Eintrag des Fensters; key = «pls:einsatz» bzw. «pls:<Rettling>». */
export interface PlsEintrag {
  key: string;
  name: string;
  punkt: LL;
}

interface Eintrag {
  key: string;
  name: string;
  punkte: LL[];
}

interface Gruppe {
  key: string;
  titel: string;
  /** Übersetzungsschlüssel statt Name (Benutzerinhalt sonst). */
  text: boolean;
  eintraege: Eintrag[];
}

interface Block {
  key: string;
  titel: string;
  gruppen: Gruppe[];
}

const LAGE_FORMEN = [
  { form: 'Punkt', titel: 'markierungen.punkte' },
  { form: 'Bereich', titel: 'markierungen.bereiche' },
  { form: 'Linie', titel: 'markierungen.linien' },
] as const;

const punkte = (p: (number | string)[][]): LL[] =>
  p.map((q) => ({ lat: Number(q[0]), lon: Number(q[1]) }));

/**
 * Seitenfenster «Markierungen» der Lagekarte (MB-02, MB-18): PLS, «Lage» (Markierungen, Bereiche und Linien der
 * Einsatzleitung) und feste Standorte (priorisiert, im Einsatzgebiet, ausserhalb) je Kategorie. Gruppen lassen sich
 * zuklappen (pro Gerät gemerkt) und mit einem Häkchen ein- und ausblenden; «Zeigen» führt die Karte hin.
 */
@Component({
  selector: 'sw-markierungen-fenster',
  imports: [TranslocoDirective],
  template: `
    <div *transloco="let t" data-test="markierungen-fenster">
      @for (b of bloecke(); track b.key) {
        <section class="block">
          <div class="kopf">
            <button
              class="link"
              [attr.aria-expanded]="!zu().has(b.key)"
              [attr.data-test]="'mb-klappen-' + b.key"
              (click)="klappen(b.key)"
            >
              {{ zu().has(b.key) ? '▸' : '▾' }}
            </button>
            <label class="zeile">
              <input
                type="checkbox"
                [checked]="sichtbar(alleKeys(b))"
                [indeterminate]="teilweise(alleKeys(b))"
                [attr.data-test]="'mb-block-' + b.key"
                (change)="umschalten.emit(alleKeys(b))"
              />
              <strong>{{ t(b.titel) }}</strong>
            </label>
          </div>
          @if (!zu().has(b.key)) {
            @for (g of b.gruppen; track g.key) {
              <div class="gruppe">
                @if (b.gruppen.length > 1 || !g.text) {
                  <div class="kopf">
                    <button
                      class="link"
                      [attr.aria-expanded]="!zu().has(g.key)"
                      (click)="klappen(g.key)"
                    >
                      {{ zu().has(g.key) ? '▸' : '▾' }}
                    </button>
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="sichtbar(keys(g))"
                        [indeterminate]="teilweise(keys(g))"
                        (change)="umschalten.emit(keys(g))"
                      />
                      @if (g.text) {
                        {{ t(g.titel) }}
                      } @else {
                        <span translate="no">{{ g.titel }}</span>
                      }
                      ({{ g.eintraege.length }})
                    </label>
                  </div>
                }
                @if (!zu().has(g.key)) {
                  <ul class="eintraege">
                    @for (e of g.eintraege; track e.key) {
                      <li class="zeile">
                        <label class="zeile">
                          <input
                            type="checkbox"
                            [checked]="!aus().has(e.key)"
                            (change)="umschalten.emit([e.key])"
                          />
                          <span translate="no">{{ e.name }}</span>
                        </label>
                        <button class="link" (click)="zeigen.emit(e.punkte)">
                          {{ t('markierungen.zeigen') }}
                        </button>
                      </li>
                    }
                  </ul>
                }
              </div>
            }
          }
        </section>
      } @empty {
        <p class="hinweis">{{ t('markierungen.keine') }}</p>
      }
    </div>
  `,
  styles: `
    .block {
      border-bottom: 1px solid var(--rand);
      padding: 0.3rem 0;
    }
    .kopf {
      display: flex;
      align-items: center;
      gap: 0.3rem;
    }
    .gruppe {
      margin-left: 1.2rem;
    }
    .eintraege {
      list-style: none;
      margin: 0 0 0 1.2rem;
      padding: 0;
    }
    .eintraege li {
      justify-content: space-between;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MarkierungenFenster {
  readonly pls = input<PlsEintrag[]>([]);
  readonly markierungen = input<MarkierungDto[]>([]);
  readonly standorte = input<Standortabschnitt<FesterStandortDto>[]>([]);
  /** Ausgeblendete Einträge (Schlüssel). */
  readonly aus = input<ReadonlySet<string>>(new Set());
  /** Text für Standorte ohne Kategorie. */
  readonly ohneKategorie = input('');
  /** Schlüssel umschalten: sind alle sichtbar, werden alle ausgeblendet, sonst alle eingeblendet. */
  readonly umschalten = output<string[]>();
  readonly zeigen = output<LL[]>();

  protected readonly zu = signal(zugeklappt());

  protected readonly bloecke = computed<Block[]>(() => {
    const aus: Block[] = [];
    if (this.pls().length) {
      aus.push({
        key: 'pls',
        titel: 'markierungen.pls',
        gruppen: [
          {
            key: 'pls-liste',
            titel: 'markierungen.pls',
            text: true,
            eintraege: this.pls().map((p) => ({ key: p.key, name: p.name, punkte: [p.punkt] })),
          },
        ],
      });
    }
    const lage = LAGE_FORMEN.map((f) => ({
      key: 'lage-' + f.form,
      titel: f.titel,
      text: true,
      eintraege: this.markierungen()
        .filter((m) => m.form === f.form)
        .map((m) => ({ key: 'mk:' + m.id, name: m.name, punkte: punkte(m.punkte) })),
    })).filter((g) => g.eintraege.length);
    if (lage.length) {
      aus.push({ key: 'lage', titel: 'markierungen.lage', gruppen: lage });
    }
    for (const a of this.standorte()) {
      aus.push({
        key: a.art,
        titel: 'markierungen.abschnitt.' + a.art,
        gruppen: a.gruppen.map((g) => ({
          key: a.art + ':' + g.id,
          titel: g.id ? g.name : this.ohneKategorie(),
          text: false,
          eintraege: g.standorte.map((s) => ({
            key: 'fs:' + s.id,
            name: s.name,
            punkte: s.punkte.length
              ? punkte(s.punkte)
              : [{ lat: Number(s.breite), lon: Number(s.laenge) }],
          })),
        })),
      });
    }
    return aus;
  });

  protected keys(g: Gruppe): string[] {
    return g.eintraege.map((e) => e.key);
  }

  protected alleKeys(b: Block): string[] {
    return b.gruppen.flatMap((g) => this.keys(g));
  }

  protected sichtbar(keys: string[]): boolean {
    return keys.some((k) => !this.aus().has(k));
  }

  protected teilweise(keys: string[]): boolean {
    const n = keys.filter((k) => this.aus().has(k)).length;
    return n > 0 && n < keys.length;
  }

  protected klappen(key: string): void {
    this.zu.update((z) => {
      const n = new Set(z);
      if (!n.delete(key)) {
        n.add(key);
      }
      zuklappenMerken(n);
      return n;
    });
  }
}
