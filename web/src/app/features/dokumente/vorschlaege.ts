import { ChangeDetectionStrategy, Component, inject, input, output, resource } from '@angular/core';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { meineVorschlaege } from '../../core/api/generiert/fn/dokumente/meine-vorschlaege';
import { vorschlaegeEingang } from '../../core/api/generiert/fn/dokumente/vorschlaege-eingang';
import { vorschlagBearbeiten } from '../../core/api/generiert/fn/dokumente/vorschlag-bearbeiten';
import { VorschlagDto } from '../../core/api/generiert/models/vorschlag-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Dateien, groesse } from './dateien';

/** Vorschläge der Mitglieder (DO-10): eigene mit Stand und Antwort, mit Redaktion auch der Eingang. */
@Component({
  selector: 'sw-vorschlaege',
  imports: [TranslocoDirective, FormsModule, DatePipe, NgTemplateOutlet, Karte, Meldung],
  template: `
    <ng-container *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (eingang()) {
        <sw-karte [titel]="t('dokumente.eingang')">
          @if (offen.error(); as e) {
            <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
          }
          <ul class="liste" data-test="eingang">
            @for (v of offen.value() ?? []; track v.id) {
              <li>
                <ng-container *ngTemplateOutlet="eintrag; context: { $implicit: v }"></ng-container>
                @if (v.stand === 'offen') {
                  <label class="feld">
                    {{ t('dokumente.antwort') }}
                    <input
                      [name]="'antwort' + v.id"
                      maxlength="2000"
                      [(ngModel)]="antworten[v.id]"
                    />
                  </label>
                  <div class="knoepfe">
                    @for (s of staende; track s) {
                      <button
                        type="button"
                        [attr.data-test]="'stand-' + s"
                        [disabled]="aktion.laeuft()"
                        (click)="bearbeiten(v, s)"
                      >
                        {{ t('dokumente.vorschlag_stand_setzen.' + s) }}
                      </button>
                    }
                  </div>
                }
              </li>
            } @empty {
              <li class="hinweis">{{ t('dokumente.keine_vorschlaege') }}</li>
            }
          </ul>
        </sw-karte>
      }
      <sw-karte [titel]="t('dokumente.meine_vorschlaege')">
        <ul class="liste" data-test="meine">
          @for (v of meine.value() ?? []; track v.id) {
            <li>
              <ng-container *ngTemplateOutlet="eintrag; context: { $implicit: v }"></ng-container>
            </li>
          } @empty {
            <li class="hinweis">{{ t('dokumente.keine_vorschlaege') }}</li>
          }
        </ul>
      </sw-karte>

      <ng-template #eintrag let-v>
        <b>{{ t('dokumente.vorschlag_art.' + v.art) }}</b>
        @if (v.eintragTitel) {
          · <span translate="no">{{ v.eintragTitel }}</span>
        }
        @if (v.titel) {
          · <span translate="no">{{ v.titel }}</span>
        }
        <span class="chip">{{ t('dokumente.vorschlag_stand.' + v.stand) }}</span>
        <small>
          <span translate="no">{{ v.person }}</span> · {{ v.erstellt | date: 'short' }}
        </small>
        @if (v.text) {
          <div class="text" translate="no">{{ v.text }}</div>
        }
        @if (v.dateiname) {
          <button type="button" (click)="datei(v)">
            <span translate="no">{{ v.dateiname }}</span> ({{ gr(v.groesse) }})
          </button>
        }
        @if (v.antwort) {
          <div class="text">
            {{ t('dokumente.antwort') }}: <span translate="no">{{ v.antwort }}</span>
          </div>
        }
      </ng-template>
    </ng-container>
  `,
  styles: `
    .liste {
      list-style: none;
      padding: 0;
    }
    .liste li {
      padding: 0.4rem 0;
      border-bottom: 1px solid rgba(0, 0, 0, 0.08);
    }
    .text {
      white-space: pre-wrap;
      margin: 0.2rem 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Vorschlaege {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly dateien = inject(Dateien);
  readonly eingang = input(false);
  readonly geaendert = output();
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly gr = groesse;
  protected readonly staende = ['uebernommen', 'abgelehnt', 'erledigt'];
  protected readonly antworten: Record<string, string> = {};

  protected readonly meine = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(meineVorschlaege, { mandant }),
  });
  protected readonly offen = resource({
    params: () => (this.eingang() && this.kontext.kennung()) || undefined,
    loader: ({ params: mandant }) => this.api.invoke(vorschlaegeEingang, { mandant }),
  });

  protected async bearbeiten(v: VorschlagDto, stand: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(vorschlagBearbeiten, {
          mandant: this.kontext.kennung(),
          id: v.id,
          body: { stand, antwort: leer(this.antworten[v.id]) },
        }),
      )
    ) {
      this.offen.reload();
      this.meine.reload();
      this.geaendert.emit();
    }
  }

  protected async datei(v: VorschlagDto): Promise<void> {
    await this.aktion.ausfuehren(null, () =>
      this.dateien.oeffnen(
        this.kontext.kennung(),
        `dokumente/vorschlaege/${v.id}/datei`,
        v.dateiname ?? 'datei',
        false,
      ),
    );
  }
}
