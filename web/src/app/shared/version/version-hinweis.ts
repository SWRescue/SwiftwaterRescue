import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  effect,
  inject,
  untracked,
} from '@angular/core';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { TranslocoDirective } from '@jsverse/transloco';
import { VersionService } from '../../core/plattform/version.service';

/** Hinweis «Neue Version verfügbar» (VS-06) und Fenster «Was ist neu» (VS-05); einmal im Rahmen der Anwendung. */
@Component({
  selector: 'sw-version-hinweis',
  imports: [TranslocoDirective],
  template: `
    <ng-container *transloco="let t">
      @if (version.neuVerfuegbar()) {
        <div class="neu" role="status" data-test="neue-version">
          <span>{{ t('version.neu_verfuegbar') }}</span>
          <button type="button" (click)="version.neuLaden()">{{ t('version.neu_laden') }}</button>
        </div>
      }
      @if (version.ungesehen().length) {
        <div class="hintergrund">
          <section
            class="fenster"
            role="dialog"
            aria-modal="true"
            aria-labelledby="was-ist-neu"
            data-test="was-ist-neu"
            tabindex="-1"
            (keydown.escape)="version.gesehen()"
          >
            <h2 id="was-ist-neu">{{ t('version.was_ist_neu') }}</h2>
            @for (a of version.ungesehen(); track a.version) {
              <h3>
                {{ a.version }} <small>{{ a.datum }}</small>
              </h3>
              <ul>
                @for (p of a.punkte; track $index) {
                  <li>{{ p }}</li>
                }
              </ul>
            } @empty {
              <p>{{ t('version.keine_aenderungen') }}</p>
            }
            <button type="button" (click)="version.gesehen()" data-test="gesehen">
              {{ t('allgemein.schliessen') }}
            </button>
          </section>
        </div>
      }
    </ng-container>
  `,
  styles: `
    .neu {
      position: fixed;
      inset: auto 0.75rem 0.75rem auto;
      z-index: 1000;
      display: flex;
      gap: 0.75rem;
      align-items: center;
      padding: 0.6rem 0.8rem;
      border: 1px solid var(--line);
      border-left: 4px solid var(--accent, var(--ok));
      border-radius: 8px;
      background: var(--card);
      box-shadow: 0 4px 16px rgb(0 0 0 / 25%);
    }
    .hintergrund {
      position: fixed;
      inset: 0;
      z-index: 1001;
      display: grid;
      place-items: center;
      background: rgb(0 0 0 / 45%);
    }
    .fenster {
      max-width: min(36rem, 92vw);
      max-height: 80vh;
      overflow: auto;
      padding: 1rem 1.2rem;
      border-radius: 10px;
      background: var(--bg);
    }
    h3 small {
      font-weight: normal;
      opacity: 0.7;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VersionHinweis {
  protected readonly version = inject(VersionService);

  constructor() {
    this.version.starten(inject(DestroyRef));
    // Nach An- und Abmeldung neu laden: Angemeldet zeigt das Testsystem den Stand (VS-03).
    const sitzung = inject(SitzungService);
    effect(() => {
      sitzung.ich();
      untracked(() => void this.version.pruefen());
    });
  }
}
