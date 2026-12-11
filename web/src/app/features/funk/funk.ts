import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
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
import { durchsagenAbfragen } from '../../core/api/generiert/fn/kommunikation/durchsagen-abfragen';
import { funkAbfragen } from '../../core/api/generiert/fn/kommunikation/funk-abfragen';
import { funkKanaeleSetzen } from '../../core/api/generiert/fn/kommunikation/funk-kanaele-setzen';
import { funkStumm } from '../../core/api/generiert/fn/kommunikation/funk-stumm';
import { gastlinkAnlegen } from '../../core/api/generiert/fn/kommunikation/gastlink-anlegen';
import { gastlinkEntfernen } from '../../core/api/generiert/fn/kommunikation/gastlink-entfernen';
import { konferenzBeitritt } from '../../core/api/generiert/fn/kommunikation/konferenz-beitritt';
import { gemeinsameKonferenzToken } from '../../core/api/generiert/fn/kommunikation/gemeinsame-konferenz-token';
import { konferenzToken } from '../../core/api/generiert/fn/kommunikation/konferenz-token';
import { FunkKanalDto } from '../../core/api/generiert/models/funk-kanal-dto';
import { neuLaden } from '../../core/echtzeit/neu-laden';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion } from '../../shared/aktion/aktion';
import { Meldung } from '../../shared/meldung/meldung';
import { QrCode } from '../../shared/qr-code';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Aufnahme, Funkaudio, aufnahmeformat } from './audio';
import { Konferenz } from './konferenz';

/** Dauer einer Durchsage als «0:12». */
export function dauer(ms: number | string): string {
  const s = Math.round(Number(ms) / 1000);
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
}

/** Adresse der Gastseite für einen Link (FK-10). */
export function gastAdresse(mandant: string, token: string): string {
  return `${location.origin}/gast/funk/${encodeURIComponent(mandant)}/${encodeURIComponent(token)}`;
}

/**
 * Seitenfenster «Funk» (FK-01 bis FK-18): Durchsagen mit Sprechtaste je Kanal, Liste mit Wiedergabe und Transkript,
 * Live-Konferenz und für die Einsatzleitung Kanäle des Einsatzes, Stummschalten und Links für Externe.
 */
@Component({
  selector: 'sw-funk',
  imports: [TranslocoDirective, FormsModule, DatePipe, Meldung, QrCode],
  template: `
    <ng-container *transloco="let t">
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'">{{ t(m.text) }}</sw-meldung>
      }
      @if (fehler(); as f) {
        <sw-meldung>{{ t(f) }}</sw-meldung>
      }
      @if (funk.value(); as f) {
        @if (!f.durchsagen && !f.konferenz) {
          <p class="hinweis">{{ t('funk.aus') }}</p>
        }
        @if (f.durchsagen && !aufnahmeMoeglich) {
          <p class="hinweis">{{ t('funk.kein_mikrofon') }}</p>
        }
        @if (wartend()) {
          <p class="hinweis" data-test="funk-wartend">
            {{ t('funk.wartend', { anzahl: wartend() }) }}
          </p>
        }
        <ul class="kanaele">
          @for (k of kanaeleMit(f.kanaele, f.konferenz); track k.id) {
            <li data-test="funk-kanal">
              @if (k.id === GEMEINSAM) {
                <b>{{ t('funk.gemeinsam') }}</b>
              } @else {
                <b translate="no">{{ k.name }}</b>
              }
              @if (k.id === GEMEINSAM) {
                <small>{{ t('funk.gemeinsam_hinweis') }}</small>
              } @else {
                <small>{{ t(k.sprechen ? 'funk.hoeren_sprechen' : 'funk.nur_hoeren') }}</small>
              }
              <div class="zeile">
                @if (f.durchsagen && k.sprechen && k.id !== GEMEINSAM && aufnahmeMoeglich) {
                  <button
                    class="sprechtaste"
                    [class.aktiv]="aufnehmend() === k.id"
                    data-test="sprechtaste"
                    (pointerdown)="aufnehmen(k, f.maxSekunden, $event)"
                    (pointerup)="aufnahmeEnde()"
                    (pointerleave)="aufnahmeEnde()"
                    (pointercancel)="aufnahmeEnde()"
                    (contextmenu)="$event.preventDefault()"
                  >
                    🎙 {{ t(aufnehmend() === k.id ? 'funk.loslassen' : 'funk.halten') }}
                  </button>
                }
                @if (f.konferenz) {
                  @if (konferenzKanal() === k.id) {
                    <button (click)="verlassen()">{{ t('funk.verlassen') }}</button>
                  } @else {
                    <button
                      [disabled]="aktion.laeuft()"
                      data-test="konferenz"
                      (click)="beitreten(k)"
                    >
                      {{ t('funk.konferenz') }}
                    </button>
                  }
                }
              </div>
              @if (konferenzKanal() === k.id && konferenz(); as kf) {
                <div class="konferenz" data-test="konferenz-aktiv">
                  @if (kf.verbunden()) {
                    @if (kf.zugang.sprechen) {
                      <button
                        class="sprechtaste"
                        [class.aktiv]="kf.sendet()"
                        (pointerdown)="kf.sprechen(true)"
                        (pointerup)="kf.sprechen(false)"
                        (pointerleave)="kf.sprechen(false)"
                        (contextmenu)="$event.preventDefault()"
                      >
                        📡 {{ t(kf.sendet() ? 'funk.loslassen' : 'funk.halten') }}
                      </button>
                    }
                    <ul>
                      @for (p of kf.teilnehmende(); track p.identitaet) {
                        <li>
                          <span translate="no">{{ p.name }}</span>
                          @if (p.spricht) {
                            🔊
                          }
                          @if (f.leitung && k.id !== GEMEINSAM) {
                            @let stumm = f.stumm.includes(k.id + ':' + p.identitaet);
                            <button
                              class="klein"
                              (click)="stummSchalten(k.id, p.identitaet, !stumm)"
                            >
                              {{ t(stumm ? 'funk.laut' : 'funk.stumm') }}
                            </button>
                          }
                        </li>
                      } @empty {
                        <li class="hinweis">{{ t('funk.allein') }}</li>
                      }
                    </ul>
                  } @else {
                    <p>{{ t('funk.verbindet') }}</p>
                  }
                </div>
              }
            </li>
          }
        </ul>

        <h3>{{ t('funk.durchsagen') }}</h3>
        <ul class="durchsagen" data-test="durchsagen">
          @for (d of durchsagen.value() ?? []; track d.id) {
            <li>
              <small>
                {{ d.aufgenommen | date: 'shortTime' }} ·
                <span translate="no">{{ d.kanal }}</span> ·
                <span translate="no">{{ d.name }}</span>
                @if (d.extern) {
                  ({{ t('funk.extern') }})
                }
                · {{ dauer(d.dauerMs) }}
              </small>
              @if (d.aufnahme) {
                <button class="klein" (click)="abspielen(d.id)">▶ {{ t('funk.abspielen') }}</button>
              }
              @if (d.transkript) {
                <p translate="no" class="transkript">{{ d.transkript }}</p>
              } @else if (d.transkriptStand === 'offen') {
                <p class="hinweis">{{ t('funk.transkript_offen') }}</p>
              }
            </li>
          } @empty {
            <li class="hinweis">{{ t('funk.keine_durchsagen') }}</li>
          }
        </ul>

        @if (f.leitung) {
          <details>
            <summary>{{ t('funk.kanaele_einsatz') }}</summary>
            @for (k of f.alleKanaele; track k.id) {
              <label class="zeile">
                <input
                  type="checkbox"
                  [checked]="gewaehlt().includes(k.id)"
                  (change)="kanalWaehlen(k.id)"
                />
                <span translate="no">{{ k.name }}</span>
              </label>
            }
            <button [disabled]="aktion.laeuft()" (click)="kanaeleSpeichern()">
              {{ t('allgemein.speichern') }}
            </button>
          </details>
          @if (f.externe) {
            <details data-test="gaeste">
              <summary>{{ t('funk.gaeste') }}</summary>
              <ul>
                @for (g of f.gaeste; track g.id) {
                  <li>
                    <span translate="no">{{ g.name }}</span> ·
                    {{ t(g.sprechen ? 'funk.hoeren_sprechen' : 'funk.nur_hoeren') }}
                    <button class="klein" (click)="gastEntfernen(g.id)">
                      {{ t('allgemein.entfernen') }}
                    </button>
                  </li>
                }
              </ul>
              <label>
                {{ t('funk.gast_name') }}
                <input [(ngModel)]="gastName" maxlength="60" />
              </label>
              <label>
                {{ t('funk.kanal') }}
                <select [(ngModel)]="gastKanal">
                  @for (k of f.kanaele; track k.id) {
                    <option [value]="k.id" translate="no">{{ k.name }}</option>
                  }
                </select>
              </label>
              <label class="zeile">
                <input type="checkbox" [(ngModel)]="gastSprechen" />
                {{ t('funk.gast_sprechen') }}
              </label>
              <button
                [disabled]="aktion.laeuft() || !gastName.trim() || !gastKanal"
                data-test="gast-anlegen"
                (click)="gastAnlegen()"
              >
                {{ t('funk.gast_anlegen') }}
              </button>
              @if (neuerLink(); as l) {
                <p class="hinweis">{{ t('funk.gast_link_hinweis') }}</p>
                <input
                  readonly
                  [value]="l"
                  data-test="gast-link"
                  (focus)="$any($event.target).select()"
                />
                <sw-qr-code [inhalt]="l" [beschreibung]="t('funk.gaeste')" />
              }
            </details>
          }
        }
      } @else if (!funk.error()) {
        <p>{{ t('allgemein.laedt') }}</p>
      }
    </ng-container>
  `,
  styles: `
    .kanaele,
    .durchsagen {
      list-style: none;
      padding: 0;
    }
    .kanaele > li,
    .durchsagen > li {
      border-bottom: 1px solid var(--rand, #ccc);
      padding: 0.4rem 0;
    }
    .sprechtaste {
      min-height: 3rem;
      touch-action: none;
      user-select: none;
    }
    .sprechtaste.aktiv {
      background: #c62828;
      color: #fff;
    }
    .transkript {
      margin: 0.2rem 0;
      font-style: italic;
    }
    .klein {
      font-size: 0.85rem;
      padding: 0.1rem 0.4rem;
    }
    input,
    select {
      font-size: 16px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Funk {
  private readonly api = inject(Api);
  private readonly kontext = inject(OrganisationKontext);
  private readonly audio = inject(Funkaudio);
  protected readonly aktion = new Aktion();
  protected readonly dauer = dauer;
  protected readonly aufnahmeMoeglich = !!aufnahmeformat() && !!navigator.mediaDevices;

  /** Einsatz. */
  readonly einsatzId = input.required<string>();
  /** Gemeinsamer Einsatz mit Partnerorganisationen (PO-09). */
  readonly gemeinsam = input(false);

  /** Pseudokanal der gemeinsamen Konferenz. */
  protected readonly GEMEINSAM = 'gemeinsam';
  private static readonly OHNE_KANAL = '00000000-0000-0000-0000-000000000000';

  protected kanaeleMit(kanaele: FunkKanalDto[], konferenz: boolean): FunkKanalDto[] {
    return konferenz && this.gemeinsam()
      ? [...kanaele, { id: this.GEMEINSAM, name: '', hoeren: true, sprechen: false }]
      : kanaele;
  }

  private readonly params = () => {
    const mandant = this.kontext.kennung();
    return mandant ? { mandant, id: this.einsatzId() } : undefined;
  };
  protected readonly funk = resource({
    params: this.params,
    loader: ({ params }) => this.api.invoke(funkAbfragen, params),
  });
  protected readonly durchsagen = resource({
    params: () => (this.funk.value()?.an ? this.params() : undefined),
    loader: ({ params }) => this.api.invoke(durchsagenAbfragen, params!),
  });
  protected readonly fehler = computed(() => {
    const e = this.funk.error();
    return e ? fehlerSchluessel(e) : null;
  });

  private readonly aufnahme = new Aufnahme();
  protected readonly aufnehmend = signal<string | null>(null);
  protected readonly wartend = signal(0);
  protected readonly konferenz = signal<Konferenz | null>(null);
  protected readonly konferenzKanal = signal<string | null>(null);
  private readonly auswahl = signal<string[] | null>(null);
  protected readonly gewaehlt = computed(
    () => this.auswahl() ?? this.funk.value()?.kanaele.map((k) => k.id) ?? [],
  );
  protected gastName = '';
  protected gastKanal = '';
  protected gastSprechen = false;
  protected readonly neuerLink = signal<string | null>(null);
  private wiedergabe: HTMLAudioElement | null = null;

  constructor() {
    neuLaden(() => {
      this.funk.reload();
      this.durchsagen.reload();
    }, this.einsatzId);
    inject(DestroyRef).onDestroy(() => {
      this.aufnahme.stoppen();
      this.wiedergabe?.pause();
      void this.verlassen();
    });
  }

  protected async aufnehmen(
    k: FunkKanalDto,
    maxSekunden: number | string,
    e: PointerEvent,
  ): Promise<void> {
    e.preventDefault();
    if (this.aufnahme.laeuft) {
      return;
    }
    let ergebnis;
    try {
      this.aufnehmend.set(k.id);
      ergebnis = await this.aufnahme.starten(Number(maxSekunden));
    } catch {
      this.aufnehmend.set(null);
      this.aktion.meldung.set({ text: 'funk.mikrofon_verweigert', fehler: true });
      return;
    }
    const a = await ergebnis;
    this.aufnehmend.set(null);
    if (!a) {
      return;
    }
    await this.aktion.ausfuehren(null, async () => {
      const d = await this.audio.senden(
        this.kontext.kennung(),
        `einsaetze/${this.einsatzId()}/funk/durchsagen?kanal=${k.id}`,
        a,
      );
      this.wartend.set(this.audio.wartend);
      if (d) {
        this.durchsagen.reload();
      }
    });
  }

  protected aufnahmeEnde(): void {
    this.aufnahme.stoppen();
  }

  protected async abspielen(durchsageId: string): Promise<void> {
    this.wiedergabe?.pause();
    await this.aktion.ausfuehren(null, async () => {
      this.wiedergabe = await this.audio.abspielen(
        this.kontext.kennung(),
        `einsaetze/${this.einsatzId()}/funk/durchsagen/${durchsageId}/audio`,
      );
    });
  }

  protected async beitreten(k: FunkKanalDto): Promise<void> {
    await this.verlassen();
    await this.aktion.ausfuehren(null, async () => {
      const zugang =
        k.id === this.GEMEINSAM
          ? await this.api.invoke(gemeinsameKonferenzToken, {
              mandant: this.kontext.kennung(),
              id: this.einsatzId(),
            })
          : await this.api.invoke(konferenzToken, {
              mandant: this.kontext.kennung(),
              id: this.einsatzId(),
              kanalId: k.id,
            });
      const kf = new Konferenz(zugang);
      this.konferenz.set(kf);
      this.konferenzKanal.set(k.id);
      await kf.beitreten();
      await this.beitrittMelden(k.id, true);
    });
  }

  protected async verlassen(): Promise<void> {
    const kf = this.konferenz();
    const kanal = this.konferenzKanal();
    this.konferenz.set(null);
    this.konferenzKanal.set(null);
    if (kf) {
      await kf.verlassen();
      if (kanal) {
        await this.beitrittMelden(kanal, false).catch(() => undefined);
      }
    }
  }

  private beitrittMelden(kanalId: string, beigetreten: boolean): Promise<void> {
    return this.api.invoke(konferenzBeitritt, {
      mandant: this.kontext.kennung(),
      id: this.einsatzId(),
      body: { kanalId: kanalId === this.GEMEINSAM ? Funk.OHNE_KANAL : kanalId, beigetreten },
    });
  }

  protected async stummSchalten(
    kanalId: string,
    identitaet: string,
    stumm: boolean,
  ): Promise<void> {
    await this.aktion.ausfuehren(null, () =>
      this.api.invoke(funkStumm, {
        mandant: this.kontext.kennung(),
        id: this.einsatzId(),
        body: { kanalId, identitaet, stumm },
      }),
    );
    this.funk.reload();
  }

  protected kanalWaehlen(id: string): void {
    const g = this.gewaehlt();
    this.auswahl.set(g.includes(id) ? g.filter((x) => x !== id) : [...g, id]);
  }

  protected async kanaeleSpeichern(): Promise<void> {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(funkKanaeleSetzen, {
          mandant: this.kontext.kennung(),
          id: this.einsatzId(),
          body: { kanaele: this.gewaehlt() },
        }),
      )
    ) {
      this.auswahl.set(null);
      this.funk.reload();
    }
  }

  protected async gastAnlegen(): Promise<void> {
    await this.aktion.ausfuehren(null, async () => {
      const neu = await this.api.invoke(gastlinkAnlegen, {
        mandant: this.kontext.kennung(),
        id: this.einsatzId(),
        body: { kanalId: this.gastKanal, name: this.gastName.trim(), sprechen: this.gastSprechen },
      });
      this.neuerLink.set(gastAdresse(this.kontext.kennung(), neu.token));
      this.gastName = '';
      this.funk.reload();
    });
  }

  protected async gastEntfernen(linkId: string): Promise<void> {
    await this.aktion.ausfuehren(null, () =>
      this.api.invoke(gastlinkEntfernen, {
        mandant: this.kontext.kennung(),
        id: this.einsatzId(),
        linkId,
      }),
    );
    this.funk.reload();
  }
}
