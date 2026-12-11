import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  resource,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { oeffentlichAbfragen } from '../../core/api/generiert/fn/einsatz/oeffentlich-abfragen';
import { oeffentlichSetzen } from '../../core/api/generiert/fn/einsatz/oeffentlich-setzen';
import { planungOeffentlichAbfragen } from '../../core/api/generiert/fn/planungen/planung-oeffentlich-abfragen';
import { planungOeffentlichSetzen } from '../../core/api/generiert/fn/planungen/planung-oeffentlich-setzen';
import { OeffentlichAnfrage } from '../../core/api/generiert/models/oeffentlich-anfrage';
import { OeffentlichDto } from '../../core/api/generiert/models/oeffentlich-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { QrCode } from '../../shared/qr-code';

/** Adresse der öffentlichen Ansicht (OE-01). */
export function oeffentlichAdresse(mandant: string, token: string): string {
  return `${location.origin}/oeffentlich/${encodeURIComponent(mandant)}/${encodeURIComponent(token)}`;
}

/**
 * Öffentliche Ansicht ein- und ausschalten (OE-01, OE-03): für einen laufenden Einsatz (Einsatzleitung) oder eine
 * vorbereitete Übung (Verwaltung der Planungen). Anonym blendet Namen aus, Log zeigt das Einsatzlog.
 */
@Component({
  selector: 'sw-oeffentlich-schalter',
  imports: [TranslocoDirective, FormsModule, Meldung, QrCode],
  template: `
    <div *transloco="let t" data-test="oeffentlich-schalter">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (stand.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      } @else if (stand.value(); as s) {
        <p class="hinweis">{{ t('oeffentlich.hinweis') }}</p>
        <label class="zeile">
          <input
            type="checkbox"
            name="anonym"
            data-test="oeffentlich-anonym"
            [(ngModel)]="anonym"
            (ngModelChange)="s.ein && setzen(true)"
          />
          {{ t('oeffentlich.anonym') }}
        </label>
        <label class="zeile">
          <input
            type="checkbox"
            name="log"
            data-test="oeffentlich-log"
            [(ngModel)]="log"
            (ngModelChange)="s.ein && setzen(true)"
          />
          {{ t('oeffentlich.log') }}
        </label>
        <button
          type="button"
          data-test="oeffentlich-umschalten"
          [disabled]="aktion.laeuft()"
          (click)="setzen(!s.ein)"
        >
          {{ t(s.ein ? 'oeffentlich.ausschalten' : 'oeffentlich.einschalten') }}
        </button>
        @if (link(); as l) {
          <p class="hinweis">{{ t('oeffentlich.link_hinweis') }}</p>
          <input
            readonly
            [value]="l"
            data-test="oeffentlich-link"
            (focus)="$any($event.target).select()"
          />
          <sw-qr-code [inhalt]="l" [beschreibung]="t('oeffentlich.titel')" />
        }
      }
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OeffentlichSchalter {
  private readonly api = inject(Api);
  readonly mandant = input.required<string>();
  /** Laufender Einsatz … */
  readonly einsatzId = input<string | null>(null);
  /** … oder vorbereitete Planung. */
  readonly planungId = input<string | null>(null);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected anonym = true;
  protected log = true;

  protected readonly stand = resource({
    params: () => ({ mandant: this.mandant(), e: this.einsatzId(), p: this.planungId() }),
    loader: ({ params: x }): Promise<OeffentlichDto> =>
      x.e
        ? this.api.invoke(oeffentlichAbfragen, { mandant: x.mandant, id: x.e })
        : this.api.invoke(planungOeffentlichAbfragen, { mandant: x.mandant, id: x.p! }),
  });
  protected readonly link = computed(() => {
    const s = this.stand.value();
    return s?.ein && s.token ? oeffentlichAdresse(this.mandant(), s.token) : null;
  });

  constructor() {
    effect(() => {
      const s = this.stand.value();
      if (s) {
        this.anonym = s.anonym;
        this.log = s.log;
      }
    });
  }

  protected async setzen(ein: boolean): Promise<void> {
    const body: OeffentlichAnfrage = { ein, anonym: this.anonym, log: this.log };
    const mandant = this.mandant();
    const e = this.einsatzId();
    const p = this.planungId();
    await this.aktion.ausfuehren(null, async () => {
      this.stand.set(
        e
          ? await this.api.invoke(oeffentlichSetzen, { mandant, id: e, body })
          : await this.api.invoke(planungOeffentlichSetzen, { mandant, id: p!, body }),
      );
    });
  }
}
