import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { rechtlichesAbfragen } from '../../core/api/generiert/fn/verwaltung/rechtliches-abfragen';
import { rechtlichesSpeichern } from '../../core/api/generiert/fn/verwaltung/rechtliches-speichern';
import { RechtlichesDto } from '../../core/api/generiert/models/rechtliches-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { OrganisationKontext } from '../organisation/organisation-kontext';

/** Grösste Datei des Logos (die data-URL wird etwa ein Drittel grösser). */
export const LOGO_MAX_BYTES = 300_000;

/** Erlaubte Bildarten des Logos. */
export const LOGO_TYPEN = ['image/png', 'image/jpeg', 'image/webp'];

/** Prüft eine Logodatei; gibt den Fehlerschlüssel oder null zurück. */
export function logoPruefen(datei: { type: string; size: number }): string | null {
  if (!LOGO_TYPEN.includes(datei.type)) {
    return 'fehler.rechtliches.logo_ungueltig';
  }
  return datei.size > LOGO_MAX_BYTES ? 'rechtliches.logo_zu_gross' : null;
}

type Feld = Exclude<keyof RechtlichesDto, 'logo'>;

const LEER: RechtlichesDto = {
  name: null,
  adresse: null,
  kontakt: null,
  verantwortlich: null,
  datenschutzkontakt: null,
  hosting: null,
  zusatzImpressum: null,
  zusatzDatenschutz: null,
  logo: null,
};

/** Verwaltung «Rechtliches» (RC-05, RC-06; Recht «legal»): Angaben für Impressum und Datenschutz und Logo. */
@Component({
  selector: 'sw-rechtliches-verwaltung',
  imports: [AenderungenMelden, TranslocoDirective, FormsModule, RouterLink, Karte, Meldung],
  template: `
    <section *transloco="let t">
      <h2>{{ t('rechtliches.verwaltung') }}</h2>
      <p class="hinweis">
        {{ t('rechtliches.verwaltung_hinweis') }}
        <a [routerLink]="['/rechtliches', kontext.kennung()]">{{ t('rechtliches.ansehen') }}</a>
      </p>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (daten.error(); as e) {
        <sw-meldung>{{ t(fehler(e)) }}</sw-meldung>
      }
      <sw-karte>
        <form swAenderungen (ngSubmit)="speichern()" data-test="rechtliches-form">
          @for (f of kurz; track f) {
            <label class="feld">
              {{ t('rechtliches.feld_' + f) }}
              <input
                [name]="f"
                [ngModel]="wert(f)"
                (ngModelChange)="setzen(f, $event)"
                maxlength="200"
              />
            </label>
          }
          @for (f of lang; track f) {
            <label class="feld">
              {{ t('rechtliches.feld_' + f) }}
              <textarea
                [name]="f"
                rows="3"
                [ngModel]="wert(f)"
                (ngModelChange)="setzen(f, $event)"
                [attr.maxlength]="f.startsWith('zusatz') ? 8000 : 1000"
              ></textarea>
            </label>
          }
          <div class="feld">
            {{ t('rechtliches.logo') }}
            @if (werte().logo; as l) {
              <img class="logo" [src]="l" alt="" data-test="logo-vorschau" />
              <button type="button" (click)="logoEntfernen()">
                {{ t('rechtliches.logo_entfernen') }}
              </button>
            }
            <input
              type="file"
              accept="image/png,image/jpeg,image/webp"
              (change)="logoWaehlen($event)"
              data-test="logo-datei"
            />
            <small class="hinweis">{{ t('rechtliches.logo_hinweis') }}</small>
          </div>
          <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
            {{ t('allgemein.speichern') }}
          </button>
        </form>
      </sw-karte>
    </section>
  `,
  styles: `
    .logo {
      display: block;
      max-height: 4rem;
      max-width: 12rem;
      background: #fff;
      padding: 0.25rem;
      margin: 0.25rem 0;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RechtlichesVerwaltung {
  private readonly api = inject(Api);
  protected readonly kontext = inject(OrganisationKontext);
  protected readonly aktion = new Aktion();
  protected readonly fehler = fehlerSchluessel;
  protected readonly kurz: Feld[] = ['name', 'verantwortlich'];
  protected readonly lang: Feld[] = [
    'adresse',
    'kontakt',
    'datenschutzkontakt',
    'hosting',
    'zusatzImpressum',
    'zusatzDatenschutz',
  ];
  protected readonly werte = signal<RechtlichesDto>(LEER);

  protected readonly daten = resource({
    params: () => this.kontext.kennung() || undefined,
    loader: ({ params: mandant }) => this.api.invoke(rechtlichesAbfragen, { mandant }),
  });

  constructor() {
    effect(() => {
      const d = this.daten.value();
      if (d) {
        this.werte.set({ ...d });
      }
    });
  }

  protected wert(f: Feld): string {
    return this.werte()[f] ?? '';
  }

  protected setzen(f: Feld, v: string): void {
    this.werte.update((w) => ({ ...w, [f]: v || null }));
  }

  protected logoEntfernen(): void {
    this.werte.update((w) => ({ ...w, logo: null }));
  }

  protected logoWaehlen(e: Event): void {
    const feld = e.target as HTMLInputElement;
    const datei = feld.files?.[0];
    feld.value = '';
    if (!datei) {
      return;
    }
    const fehler = logoPruefen(datei);
    if (fehler) {
      this.aktion.meldung.set({ text: fehler, fehler: true });
      return;
    }
    const leser = new FileReader();
    leser.onload = () => this.werte.update((w) => ({ ...w, logo: String(leser.result) }));
    leser.readAsDataURL(datei);
  }

  protected async speichern(): Promise<void> {
    await this.aktion.ausfuehren('organisation.gespeichert', () =>
      this.api.invoke(rechtlichesSpeichern, {
        mandant: this.kontext.kennung(),
        body: this.werte(),
      }),
    );
  }
}
