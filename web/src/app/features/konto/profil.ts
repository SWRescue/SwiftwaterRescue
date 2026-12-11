import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  inject,
  resource,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { Api } from '../../core/api/generiert/api';
import { profilAendern } from '../../core/api/generiert/fn/konto/profil-aendern';
import { profilbildSetzen } from '../../core/api/generiert/fn/konto/profilbild-setzen';
import { sitzungBeenden } from '../../core/api/generiert/fn/konto/sitzung-beenden';
import { sitzungenAbfragen } from '../../core/api/generiert/fn/konto/sitzungen-abfragen';
import { SPRACHEN, startSprache } from '../../core/i18n/sprachen';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Farbschema, FarbschemaService } from '../../shared/farbschema/farbschema.service';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';

import { wachhaltenMoeglich } from '../../shared/farbschema/wachhalten';
/** Kantenlänge des verkleinerten Profilbilds; so bleibt die Data-URL unter der Grenze des Servers. */
const BILD_PX = 256;

/**
 * Profil: Name, E-Mail, Sprache (ML-02), Einheit der Geschwindigkeiten (KO-09), Profilbild (KO-11),
 * angemeldete Geräte (KO-08) und Farbschema dieses Browsers (FS-02).
 */
@Component({
  selector: 'sw-profil',
  imports: [TranslocoDirective, FormsModule, DatePipe, Karte, Meldung],
  template: `
    <ng-container *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="profil-meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      <sw-karte [titel]="t('profil.titel')">
        <form (ngSubmit)="speichern()" data-test="profil">
          <div class="knoepfe">
            @if (bild()?.startsWith('data:image/')) {
              <img class="profilbild" [src]="bild()" [alt]="t('profil.bild')" />
            }
            <label class="knopf">
              {{ t('profil.bild_waehlen') }}
              <input
                class="unsichtbar"
                type="file"
                accept="image/png,image/jpeg,image/webp,image/gif"
                (change)="bildWaehlen($event)"
              />
            </label>
            @if (bild()) {
              <button type="button" [disabled]="aktion.laeuft()" (click)="bildSetzen(null)">
                {{ t('profil.bild_entfernen') }}
              </button>
            }
          </div>
          <label class="feld"
            >{{ t('konto.name') }}<input name="name" [(ngModel)]="name" required maxlength="100"
          /></label>
          <label class="feld"
            >{{ t('konto.email') }}<input name="email" type="email" [(ngModel)]="email"
          /></label>
          <label class="feld">
            {{ t('allgemein.sprache') }}
            <select name="sprache" [(ngModel)]="sprache">
              <option value="">{{ t('profil.automatisch') }}</option>
              @for (s of sprachen; track s) {
                <option [value]="s">{{ t('sprachen.' + s) }}</option>
              }
            </select>
          </label>
          <label class="feld">
            {{ t('profil.geschwindigkeit') }}
            <select name="geschwindigkeit" [(ngModel)]="geschwindigkeit">
              <option value="">{{ t('profil.wie_organisation') }}</option>
              <option value="ms">{{ t('einheit.ms') }}</option>
              <option value="kmh">{{ t('einheit.kmh') }}</option>
              <option value="beide">{{ t('einheit.beide') }}</option>
            </select>
          </label>
          <button class="haupt" type="submit" [disabled]="aktion.laeuft()">
            {{ t('allgemein.speichern') }}
          </button>
        </form>
      </sw-karte>

      <sw-karte [titel]="t('farbschema.titel')">
        <label class="feld">
          <span class="unsichtbar">{{ t('farbschema.titel') }}</span>
          <select
            [ngModel]="farbschema.wahl()"
            (ngModelChange)="schema($event)"
            data-test="farbschema-wahl"
          >
            <option value="auto">{{ t('farbschema.auto') }}</option>
            <option value="dunkel">{{ t('farbschema.dunkel') }}</option>
            <option value="hell">{{ t('farbschema.hell') }}</option>
            <option value="nacht">{{ t('farbschema.nacht') }}</option>
            <option value="nachtauto">{{ t('farbschema.nachtauto') }}</option>
          </select>
        </label>
        <label class="zeile">
          <input
            type="checkbox"
            [checked]="farbschema.handschuh()"
            (change)="farbschema.handschuhSetzen($any($event.target).checked)"
            data-test="handschuh"
          />
          {{ t('farbschema.handschuh') }}
        </label>
        <label class="zeile">
          <input
            type="checkbox"
            [checked]="farbschema.wachHalten()"
            (change)="farbschema.wachHaltenSetzen($any($event.target).checked)"
            data-test="wachhalten"
          />
          {{ t('farbschema.wachhalten') }}
        </label>
        @if (!wachMoeglich) {
          <p class="hinweis">{{ t('farbschema.wachhalten_nicht') }}</p>
        }
        <p class="hinweis">{{ t('farbschema.erklaerung') }}</p>
      </sw-karte>

      <sw-karte [titel]="t('profil.geraete')">
        <ul data-test="geraete">
          @for (s of sitzungen.value() ?? []; track s.id) {
            <li>
              {{ t('geraeteart.' + s.art) }}
              @if (s.geraet) {
                <span translate="no">· {{ s.geraet }}</span>
              }
              @if (s.appVersion) {
                <span translate="no">· {{ s.appVersion }}</span>
              }
              <span class="hinweis"
                >· {{ t('profil.zuletzt') }}
                {{ s.zuletztVerwendetAm | date: 'dd.MM.yyyy HH:mm' }}</span
              >
              @if (s.aktuell) {
                <span class="chip gut">{{ t('profil.dieses_geraet') }}</span>
              } @else {
                <button type="button" [disabled]="aktion.laeuft()" (click)="abmelden(s.id)">
                  {{ t('profil.abmelden') }}
                </button>
              }
            </li>
          }
        </ul>
      </sw-karte>
    </ng-container>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Profil implements OnInit {
  private readonly api = inject(Api);
  private readonly sitzung = inject(SitzungService);
  private readonly transloco = inject(TranslocoService);
  protected readonly farbschema = inject(FarbschemaService);
  protected readonly wachMoeglich = wachhaltenMoeglich();
  protected readonly aktion = new Aktion();
  protected readonly sprachen = SPRACHEN;

  protected readonly name = signal('');
  protected readonly email = signal('');
  protected readonly sprache = signal('');
  protected readonly geschwindigkeit = signal('');
  protected readonly bild = signal<string | null>(null);

  protected readonly sitzungen = resource({ loader: () => this.api.invoke(sitzungenAbfragen) });

  ngOnInit(): void {
    const ich = this.sitzung.ich();
    if (ich) {
      this.name.set(ich.name);
      this.email.set(ich.email ?? '');
      this.sprache.set(ich.sprache ?? '');
      this.geschwindigkeit.set(ich.geschwindigkeit ?? '');
      this.bild.set(ich.profilbild);
    }
  }

  protected async speichern(): Promise<void> {
    await this.aktion.ausfuehren('organisation.gespeichert', async () => {
      await this.api.invoke(profilAendern, {
        body: {
          name: this.name().trim(),
          email: leer(this.email()),
          sprache: leer(this.sprache()),
          geschwindigkeit: leer(this.geschwindigkeit()),
        },
      });
      await this.sitzung.ichLaden();
      if (!this.sprache()) {
        // «Automatisch»: wieder die Sprache des Geräts
        globalThis.localStorage?.removeItem('sprache');
        this.transloco.setActiveLang(startSprache());
      }
    });
  }

  protected schema(wert: Farbschema): void {
    this.farbschema.waehlen(wert);
  }

  protected async bildWaehlen(ereignis: Event): Promise<void> {
    const datei = (ereignis.target as HTMLInputElement).files?.[0];
    if (!datei) {
      return;
    }
    try {
      await this.bildSetzen(await verkleinern(datei));
    } catch {
      this.aktion.meldung.set({ text: 'profil.bild_ungueltig', fehler: true });
    }
  }

  protected async bildSetzen(bild: string | null): Promise<void> {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(profilbildSetzen, { body: { bild } }),
      )
    ) {
      this.bild.set(bild);
      await this.sitzung.ichLaden();
    }
  }

  protected async abmelden(id: string): Promise<void> {
    if (
      await this.aktion.ausfuehren('profil.abgemeldet', () =>
        this.api.invoke(sitzungBeenden, { id }),
      )
    ) {
      this.sitzungen.reload();
    }
  }
}

/** Bild quadratisch zuschneiden und als JPEG verkleinern. */
async function verkleinern(datei: File): Promise<string> {
  const bild = await createImageBitmap(datei);
  const seite = Math.min(bild.width, bild.height);
  const leinwand = document.createElement('canvas');
  leinwand.width = BILD_PX;
  leinwand.height = BILD_PX;
  const ctx = leinwand.getContext('2d');
  if (!ctx) {
    throw new Error('Kein Canvas');
  }
  ctx.drawImage(
    bild,
    (bild.width - seite) / 2,
    (bild.height - seite) / 2,
    seite,
    seite,
    0,
    0,
    BILD_PX,
    BILD_PX,
  );
  return leinwand.toDataURL('image/jpeg', 0.85);
}
