import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { funktionenSpeichern } from '../../core/api/generiert/fn/einsatzkonfiguration/funktionen-speichern';
import { EinsatztypDto } from '../../core/api/generiert/models/einsatztyp-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext, farbe } from '../organisation/organisation-kontext';
import { Konfiguration } from './konfiguration';

/** Funktionen der Einsatz-App je Einsatztyp ein- und ausschalten (FU-01 bis FU-03). */
@Component({
  selector: 'sw-funktionen',
  imports: [TranslocoDirective, Meldung],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <h2>{{ t('funktion.titel') }}</h2>
      <p class="hinweis">{{ t('funktion.hinweis') }}</p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (konfiguration.daten.error()) {
        <sw-meldung>{{ t(fehler(konfiguration.daten.error())) }}</sw-meldung>
      }
      <div class="tabelle">
        <table class="liste" data-test="funktionen">
          <thead>
            <tr>
              <th>{{ t('funktion.spalte') }}</th>
              @for (typ of typen(); track typ.id) {
                <th>
                  <span class="punkt" [style.background]="farbe(typ.farbe)"></span>
                  <span translate="no">{{ typ.name }}</span>
                </th>
              }
            </tr>
          </thead>
          <tbody>
            @for (f of funktionen(); track f) {
              <tr>
                <td>{{ t('funktion.' + f) }}</td>
                @for (typ of typen(); track typ.id) {
                  <td>
                    <input
                      type="checkbox"
                      [attr.aria-label]="t('funktion.' + f) + ' – ' + typ.name"
                      [checked]="!typ.funktionenAus.includes(f)"
                      [disabled]="aktion.laeuft()"
                      (change)="umschalten(typ, f, $any($event.target).checked)"
                    />
                  </td>
                }
              </tr>
            }
          </tbody>
        </table>
      </div>
    </section>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Funktionen {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  protected readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly farbe = farbe;
  protected readonly fehler = fehlerSchluessel;

  protected readonly typen = computed(() => this.konfiguration.daten.value()?.einsatztypen ?? []);
  protected readonly funktionen = computed(
    () => this.konfiguration.daten.value()?.funktionen ?? [],
  );

  protected async umschalten(typ: EinsatztypDto, funktion: string, an: boolean): Promise<void> {
    const aus = an
      ? typ.funktionenAus.filter((f) => f !== funktion)
      : [...typ.funktionenAus, funktion];
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(funktionenSpeichern, {
        mandant: this.kontext.kennung(),
        id: typ.id,
        body: aus,
      }),
    );
    if (ok) {
      this.konfiguration.daten.reload();
    }
  }
}
