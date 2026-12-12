import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { DEMO_MANDANT, DemoModus } from '../../core/demo/demo-modus';
import { Alarm } from '../../core/echtzeit/alarm';
import { EchtzeitService } from '../../core/echtzeit/echtzeit.service';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Api } from '../../core/api/generiert/api';
import { festeStandorteAbfragen } from '../../core/api/generiert/fn/lage/feste-standorte-abfragen';
import { meineEinsatztypenAbfragen } from '../../core/api/generiert/fn/einsatzkonfiguration/meine-einsatztypen-abfragen';
import {
  DemoServer,
  DemoStand,
  DemoVorgaben,
  TAKT_S,
  neuerStand,
  vorgabenUebernehmen,
} from './demo-server';

/** Schlüssel des Demo-Stands im sessionStorage: bleibt beim Neuladen, endet mit dem Tab (DM-03). */
export const DEMO_SPEICHER = 'sw-demo';

/** Gespeicherten Stand lesen; ungültig oder fehlend = null. */
export function demoLaden(): DemoStand | null {
  try {
    const s = JSON.parse(sessionStorage.getItem(DEMO_SPEICHER) ?? 'null') as DemoStand | null;
    return s?.version === 1 && Array.isArray(s.einsaetze) ? s : null;
  } catch {
    return null;
  }
}

/**
 * Demo-Modus (DM-01–DM-07): Einsatz-App mit dem Demo-Server im Browser, dauernd als «DEMO» gekennzeichnet. Die
 * Leiste schaltet Simulation und Leitungsrechte, startet neu (mit oder ohne Beispieldaten) und beendet das Demo.
 */
@Component({
  selector: 'sw-demo',
  imports: [TranslocoDirective, RouterOutlet, Alarm],
  providers: [OrganisationKontext],
  template: `
    <div *transloco="let t" class="demo-rahmen">
      <div
        class="demo-leiste"
        role="region"
        [attr.aria-label]="t('demo.titel')"
        data-test="demo-leiste"
      >
        <button
          type="button"
          class="demo-marke"
          [attr.aria-expanded]="offen()"
          (click)="offen.set(!offen())"
          data-test="demo-marke"
        >
          DEMO {{ offen() ? '▴' : '▾' }}
        </button>
        @if (offen()) {
          <div class="demo-schalter">
            <label>
              <input
                type="checkbox"
                [checked]="simulation()"
                (change)="simulationSchalten($any($event.target).checked)"
                data-test="demo-simulation"
              />
              {{ t('demo.simulation') }}
            </label>
            <label>
              <input
                type="checkbox"
                [checked]="leitung()"
                (change)="leitungSchalten($any($event.target).checked)"
                data-test="demo-leitung"
              />
              {{ t('demo.leitung') }}
            </label>
            <button type="button" (click)="neustart(true)" data-test="demo-neu-daten">
              {{ t('demo.neu_daten') }}
            </button>
            <button type="button" (click)="neustart(false)" data-test="demo-neu-leer">
              {{ t('demo.neu_leer') }}
            </button>
            <button type="button" (click)="beenden()" data-test="demo-beenden">
              {{ t('demo.beenden') }}
            </button>
          </div>
        }
      </div>
      <div class="demo-inhalt">
        <router-outlet />
      </div>
      <sw-alarm [mandant]="mandant" pfad="/demo/einsaetze" />
    </div>
  `,
  styles: `
    .demo-rahmen {
      display: flex;
      flex-direction: column;
      min-height: 100dvh;
    }
    /* Oben in der Mitte: rechts liegen die Seitenfenster mit ihrem Knopf «Schliessen». */
    .demo-leiste {
      position: fixed;
      top: 0.5rem;
      left: 50%;
      transform: translateX(-50%);
      z-index: 950;
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.3rem;
    }
    .demo-marke {
      background: #e1a500;
      color: #000;
      border: none;
      border-radius: 1rem;
      padding: 0.3rem 0.8rem;
      font-weight: 700;
      letter-spacing: 0.15em;
      box-shadow: 0 0.1rem 0.4rem var(--schatten);
    }
    .demo-schalter {
      display: grid;
      gap: 0.4rem;
      padding: 0.6rem;
      border-radius: 0.5rem;
      background: var(--panel);
      color: var(--tx);
      border: 2px solid #e1a500;
      box-shadow: 0 0.2rem 0.8rem var(--schatten);
      max-width: min(18rem, calc(100vw - 1rem));
    }
    .demo-inhalt {
      position: relative;
      flex: 1;
      display: flex;
      flex-direction: column;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Demo {
  private readonly modus = inject(DemoModus);
  private readonly kontext = inject(OrganisationKontext);
  private readonly echtzeit = inject(EchtzeitService);
  private readonly sitzung = inject(SitzungService);
  private readonly router = inject(Router);
  private readonly transloco = inject(TranslocoService);
  private readonly api = inject(Api);
  /** Angemeldet: die eigene Organisation, aus der ein Demo «ohne Daten» die Vorgaben liest (DM-08). */
  private readonly organisation = this.kontext.kennung();
  protected readonly mandant = DEMO_MANDANT;
  protected readonly simulation = signal(true);
  protected readonly leitung = signal(true);
  protected readonly offen = signal(false);
  private readonly server: DemoServer;
  private zaehler = 0;

  constructor() {
    const gespeichert = demoLaden();
    this.server = new DemoServer(gespeichert ?? neuerStand(true, this.ich()), (id) =>
      this.geaendert(id),
    );
    this.server.beiNachricht = (einsatzId, name, text) =>
      this.melden('nachricht', einsatzId, name, text, 'Normal');
    this.uebernehmen();
    this.modus.bearbeiter = (methode, pfad, body) => {
      const antwort = this.server.bearbeiten(methode, pfad, body);
      if (methode !== 'GET') {
        this.speichern();
      }
      return antwort;
    };
    this.modus.ueberServer.set(this.sitzung.angemeldet());
    this.modus.aktiv.set(true);
    untracked(() => this.kontext.kennung.set(DEMO_MANDANT));
    if (!gespeichert) {
      this.speichern();
      this.alarm();
    }
    const zeitgeber = setInterval(() => {
      if (document.visibilityState === 'visible') {
        this.server.takt();
        this.speichern();
      }
    }, TAKT_S * 1000);
    inject(DestroyRef).onDestroy(() => {
      clearInterval(zeitgeber);
      this.modus.aktiv.set(false);
      this.modus.ichId.set(null);
      this.modus.ueberServer.set(false);
      this.modus.bearbeiter = null;
    });
  }

  /** Angemeldet die eigene Person (nur gelesen), sonst eine Demo-Person (DM-02). */
  private ich(): { id: string; name: string } {
    const ich = this.sitzung.ich();
    return ich
      ? { id: ich.id, name: ich.name }
      : { id: 'demo-ich', name: this.transloco.translate('demo.ich') };
  }

  private uebernehmen(): void {
    this.simulation.set(this.server.stand.simulation);
    this.leitung.set(this.server.stand.leitung);
    this.modus.ichId.set(this.server.stand.ich.id);
  }

  private speichern(): void {
    try {
      sessionStorage.setItem(DEMO_SPEICHER, JSON.stringify(this.server.stand));
    } catch {
      // Speicher voll oder gesperrt: das Demo läuft weiter, nur ohne Stand beim Neuladen.
    }
  }

  private geaendert(einsatzId: string | null): void {
    this.echtzeit.aenderung.set({ einsatzId: einsatzId ?? '', nummer: ++this.zaehler });
  }

  private alle(): void {
    for (const e of this.server.stand.einsaetze) {
      this.geaendert(e.einsatz.id);
    }
  }

  /** Meldung des Geräts mit «DEMO –» (DM-07). */
  private melden(art: string, einsatzId: string, titel: string, text: string, stufe: string) {
    this.echtzeit.meldung.set({
      art,
      mandant: DEMO_MANDANT,
      einsatzId,
      stufe,
      titel: 'DEMO – ' + titel,
      text,
      farbe: null,
      ton: null,
    });
  }

  /** Alarm des Beispieleinsatzes mit Stufe «Hoch», ohne Dauerton (DM-07). */
  private alarm(): void {
    const e = this.server.stand.einsaetze.find((x) => !x.einsatz.beendet);
    if (e) {
      this.melden('alarm', e.einsatz.id, e.einsatz.typname, e.einsatz.meldung, 'Hoch');
    }
  }

  protected simulationSchalten(an: boolean): void {
    this.server.stand.simulation = an;
    this.simulation.set(an);
    this.speichern();
  }

  protected leitungSchalten(an: boolean): void {
    this.server.stand.leitung = an;
    this.leitung.set(an);
    this.speichern();
    this.alle();
  }

  /** Vorgaben der Organisation (DM-08): aktive feste Standorte und Einsatztypen; ohne Anmeldung oder bei Fehlern keine. */
  private async vorgaben(): Promise<DemoVorgaben | null> {
    const mandant = this.organisation;
    if (!this.sitzung.angemeldet() || !mandant || mandant === DEMO_MANDANT) {
      return null;
    }
    const [standorte, typen] = await Promise.all([
      this.api.invoke(festeStandorteAbfragen, { mandant }).catch(() => null),
      this.api.invoke(meineEinsatztypenAbfragen, { mandant }).catch(() => []),
    ]);
    return {
      standorte: standorte
        ? { ...standorte, standorte: standorte.standorte.filter((x) => x.aktiv) }
        : null,
      typen,
    };
  }

  protected async neustart(beispiel: boolean): Promise<void> {
    const stand = neuerStand(beispiel, this.ich());
    const v = beispiel ? null : await this.vorgaben();
    this.server.stand = v ? vorgabenUebernehmen(stand, v) : stand;
    this.uebernehmen();
    this.speichern();
    await this.router.navigate(['/demo', 'einsaetze']);
    this.alle();
    this.geaendert(null);
    if (beispiel) {
      this.alarm();
    }
  }

  protected async beenden(): Promise<void> {
    sessionStorage.removeItem(DEMO_SPEICHER);
    await this.router.navigate(['/']);
  }
}
