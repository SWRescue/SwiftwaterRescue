import { Component, inject, input, resource } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { partnerAufgebotAbfragen } from '../../core/api/generiert/fn/einsatz/partner-aufgebot-abfragen';
import { PartnerAuswahl } from '../../core/api/generiert/models/partner-auswahl';
import { DemoModus } from '../../core/demo/demo-modus';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Gewählte Gruppen je Partnerorganisation (Kennung der Vereinbarung → Gruppen beim Partner). */
export type PartnerWahl = Map<string, Set<string>>;

/** Auswahl für die Anfrage; Partner ohne gewählte Gruppe fallen weg. */
export function partnerAuswahl(wahl: PartnerWahl): PartnerAuswahl[] {
  return [...wahl]
    .filter(([, g]) => g.size > 0)
    .map(([partnerId, g]) => ({ partnerId, gruppen: [...g] }));
}

/**
 * Gruppen von Partnerorganisationen mit aufbieten (PO-03, PO-04): zeigt je Partner die freigegebenen Gruppen
 * für den Einsatztyp. Ohne Partner, ohne Recht oder im Demo bleibt der Bereich leer.
 */
@Component({
  selector: 'sw-partner-aufgebot',
  imports: [TranslocoDirective],
  template: `
    <ng-container *transloco="let t">
      @if (partner.value(); as liste) {
        @if (liste.length > 0) {
          <details data-test="partner-aufgebot">
            <summary>{{ t('foederation.aufgebot_partner') }}</summary>
            @for (p of liste; track p.partnerId) {
              <div class="partner">
                <b translate="no">{{ p.name }}</b>
                @if (p.fehler) {
                  <small class="hinweis">{{ t('fehler.' + p.fehler) }}</small>
                } @else if (p.gruppen.length === 0) {
                  <small class="hinweis">{{ t('foederation.keine_gruppen') }}</small>
                }
                @for (g of p.gruppen; track g.id) {
                  <label class="zeile">
                    <input
                      type="checkbox"
                      [checked]="gewaehlt(p.partnerId, g.id)"
                      (change)="umschalten(p.partnerId, g.id)"
                      data-test="partner-gruppe"
                    />
                    <span translate="no">{{ g.name }}</span>
                    <small class="hinweis">{{
                      t('foederation.mitglieder', { n: g.mitglieder })
                    }}</small>
                  </label>
                }
              </div>
            }
            <small class="hinweis">{{ t('foederation.aufgebot_hinweis') }}</small>
          </details>
        }
      }
    </ng-container>
  `,
  styles: `
    .partner {
      margin: 0.4rem 0;
    }
    .partner b {
      display: block;
    }
  `,
})
export class PartnerAufgebot {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly demo = inject(DemoModus);

  /** Einsatztyp, für den aufgeboten wird. */
  readonly typId = input.required<string>();
  /** Auswahl, die der Bereich direkt verändert. */
  readonly wahl = input.required<PartnerWahl>();

  protected readonly partner = resource({
    params: () =>
      this.demo.aktiv() ? undefined : { mandant: this.kontext.kennung(), id: this.typId() },
    loader: ({ params }) => this.api.invoke(partnerAufgebotAbfragen, params),
  });

  protected gewaehlt(partnerId: string, gruppe: string): boolean {
    return this.wahl().get(partnerId)?.has(gruppe) ?? false;
  }

  protected umschalten(partnerId: string, gruppe: string): void {
    const w = this.wahl();
    const g = w.get(partnerId) ?? new Set<string>();
    if (!g.delete(gruppe)) {
      g.add(gruppe);
    }
    w.set(partnerId, g);
  }
}
