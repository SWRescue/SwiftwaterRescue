import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { ablageAbfragen } from '../../core/api/generiert/fn/dokumente/ablage-abfragen';
import { dokumentFreigabeZuruecknehmen } from '../../core/api/generiert/fn/dokumente/dokument-freigabe-zuruecknehmen';
import { dokumentFreigabenAbfragen } from '../../core/api/generiert/fn/dokumente/dokument-freigaben-abfragen';
import { dokumentFreigeben } from '../../core/api/generiert/fn/dokumente/dokument-freigeben';
import { OrdnerDto } from '../../core/api/generiert/models/ordner-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { QrCode } from '../../shared/qr-code';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Adresse der Gastseite eines freigegebenen Dokuments. */
export function dokumentAdresse(mandant: string, token: string): string {
  return `${location.origin}/gast/dokumente/${encodeURIComponent(mandant)}/${encodeURIComponent(token)}`;
}

/** Ob ein Ordner selbst oder ein übergeordneter Ordner mit Externen teilbar ist. */
export function teilbar(ordner: readonly OrdnerDto[], id: string): boolean {
  const nachId = new Map(ordner.map((o) => [o.id, o]));
  const gesehen = new Set<string>();
  for (
    let o = nachId.get(id);
    o && !gesehen.has(o.id);
    o = o.elternId ? nachId.get(o.elternId) : undefined
  ) {
    gesehen.add(o.id);
    if (o.teilbar) return true;
  }
  return false;
}

/**
 * Dokumente für Externe im Einsatz (DO-11): die Einsatzleitung gibt einen Eintrag über einen Link frei, sieht die
 * Abrufe und nimmt die Freigabe zurück. Mit dem Ende des Einsatzes erlöschen alle Freigaben.
 */
@Component({
  selector: 'sw-externe-dokumente',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung, QrCode],
  template: `
    <div *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (freigaben.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      <ul class="liste" data-test="freigaben">
        @for (f of freigaben.value() ?? []; track f.id) {
          <li>
            <b translate="no">{{ f.titel }}</b>
            <small>
              · {{ f.erstellt | date: 'shortTime' }} ·
              {{ t('externedokumente.abrufe', { anzahl: f.abrufe }) }}
              @if (f.herunterladen) {
                · {{ t('externedokumente.mit_download') }}
              }
            </small>
            @if (f.gueltig) {
              <button type="button" class="klein" (click)="zuruecknehmen(f.id)">
                {{ t('externedokumente.zuruecknehmen') }}
              </button>
            } @else {
              <span class="chip">{{ t('externedokumente.abgelaufen') }}</span>
            }
          </li>
        } @empty {
          <li class="hinweis">{{ t('externedokumente.keine') }}</li>
        }
      </ul>
      <label class="feld">
        {{ t('externedokumente.eintrag') }}
        <select name="eintrag" data-test="freigabe-eintrag" [(ngModel)]="eintragId">
          <option value="">–</option>
          @for (e of eintraege(); track e.id) {
            <option [value]="e.id" translate="no">{{ e.titel }}{{ e.teilbar ? '' : ' 🔒' }}</option>
          }
        </select>
      </label>
      <label class="zeile">
        <input name="hl" type="checkbox" [(ngModel)]="herunterladen" />
        {{ t('externedokumente.herunterladen') }}
      </label>
      <button
        type="button"
        data-test="freigeben"
        [disabled]="aktion.laeuft() || !eintragId"
        (click)="freigeben()"
      >
        {{ t('externedokumente.freigeben') }}
      </button>
      @if (neuerLink(); as l) {
        <p class="hinweis">{{ t('externedokumente.link_hinweis') }}</p>
        <input
          readonly
          [value]="l"
          data-test="dokument-link"
          (focus)="$any($event.target).select()"
        />
        <sw-qr-code [inhalt]="l" [beschreibung]="t('externedokumente.titel')" />
      }
    </div>
  `,
  styles: `
    .liste {
      list-style: none;
      padding: 0;
    }
    .liste li {
      padding: 0.3rem 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExterneDokumente {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  readonly einsatzId = input.required<string>();
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly neuerLink = signal<string | null>(null);
  protected eintragId = '';
  protected herunterladen = false;

  private readonly params = () =>
    this.kontext.kennung()
      ? { mandant: this.kontext.kennung(), einsatzId: this.einsatzId() }
      : undefined;
  protected readonly freigaben = resource({
    params: this.params,
    loader: ({ params }) => this.api.invoke(dokumentFreigabenAbfragen, params),
  });
  private readonly ablage = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(ablageAbfragen, { mandant }),
  });
  /** Aktive Einträge, teilbare zuerst. */
  protected readonly eintraege = computed(() => {
    const a = this.ablage.value();
    if (!a) return [];
    return a.eintraege
      .filter((e) => e.aktiv)
      .map((e) => ({ id: e.id, titel: e.titel, teilbar: teilbar(a.ordner, e.ordnerId) }))
      .sort((x, y) => Number(y.teilbar) - Number(x.teilbar) || x.titel.localeCompare(y.titel));
  });

  protected async freigeben(): Promise<void> {
    const p = this.params();
    if (!p) return;
    let token = '';
    if (
      await this.aktion.ausfuehren(null, async () => {
        token = (
          await this.api.invoke(dokumentFreigeben, {
            ...p,
            body: { eintragId: this.eintragId, herunterladen: this.herunterladen, proStunde: null },
          })
        ).token;
      })
    ) {
      this.neuerLink.set(dokumentAdresse(p.mandant, token));
      this.eintragId = '';
      this.freigaben.reload();
    }
  }

  protected async zuruecknehmen(id: string): Promise<void> {
    const p = this.params();
    if (!p) return;
    if (
      await this.aktion.ausfuehren(null, () =>
        this.api.invoke(dokumentFreigabeZuruecknehmen, { ...p, id }),
      )
    ) {
      this.freigaben.reload();
    }
  }
}
