import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { Zahlbereich } from '../../shared/verwaltung/zahlbereich';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  resource,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Api } from '../../core/api/generiert/api';
import { ApiConfiguration } from '../../core/api/generiert/api-configuration';
import { funkTypAendern } from '../../core/api/generiert/fn/kommunikation/funk-typ-aendern';
import { funkVerwaltungAbfragen } from '../../core/api/generiert/fn/kommunikation/funk-verwaltung-abfragen';
import { funkeinstellungenAendern } from '../../core/api/generiert/fn/kommunikation/funkeinstellungen-aendern';
import { kanalAendern } from '../../core/api/generiert/fn/kommunikation/kanal-aendern';
import { kanalAnlegen } from '../../core/api/generiert/fn/kommunikation/kanal-anlegen';
import { mailPruefen } from '../../core/api/generiert/fn/kommunikation/mail-pruefen';
import { mailalarmAbfragen } from '../../core/api/generiert/fn/kommunikation/mailalarm-abfragen';
import { mailpostfachAbrufen } from '../../core/api/generiert/fn/kommunikation/mailpostfach-abrufen';
import { mailpostfachAendern } from '../../core/api/generiert/fn/kommunikation/mailpostfach-aendern';
import { mailpostfachTesten } from '../../core/api/generiert/fn/kommunikation/mailpostfach-testen';
import { mailregelAendern } from '../../core/api/generiert/fn/kommunikation/mailregel-aendern';
import { mailschluesselErneuern } from '../../core/api/generiert/fn/kommunikation/mailschluessel-erneuern';
import { medienserverTesten } from '../../core/api/generiert/fn/kommunikation/medienserver-testen';
import { transkriptionTesten } from '../../core/api/generiert/fn/kommunikation/transkription-testen';
import { FunkTypDto } from '../../core/api/generiert/models/funk-typ-dto';
import { FunkeinstellungenAnfrage } from '../../core/api/generiert/models/funkeinstellungen-anfrage';
import { KanalAnfrage } from '../../core/api/generiert/models/kanal-anfrage';
import { MailpostfachAnfrage } from '../../core/api/generiert/models/mailpostfach-anfrage';
import { MailpruefungAnfrage } from '../../core/api/generiert/models/mailpruefung-anfrage';
import { MailpruefungDto } from '../../core/api/generiert/models/mailpruefung-dto';
import { MailregelDto } from '../../core/api/generiert/models/mailregel-dto';
import { VerbindungstestDto } from '../../core/api/generiert/models/verbindungstest-dto';
import { fehlerSchluessel } from '../../core/fehler';
import { Aktion, leer } from '../../shared/aktion/aktion';
import { Karte } from '../../shared/karte/karte';
import { Meldung } from '../../shared/meldung/meldung';
import { ALARMSTUFEN, Konfiguration } from '../einsatzkonfiguration/konfiguration';
import { umschalten } from '../lage-verwaltung/lage-einstellungen';
import { OrganisationKontext } from '../organisation/organisation-kontext';
import { Zielgruppe } from './zielgruppe';

const AUFBEWAHRUNGEN = ['beides', 'transkript', 'aufnahme', 'nichts'];

/** Kanal im Formular; ohne Id = neu. */
interface KanalEntwurf extends KanalAnfrage {
  id: string | null;
}

/** Regel im Formular mit Listen als Text. */
interface RegelEntwurf extends MailregelDto {
  woerter: string;
  absenderText: string;
}

/** Liste aus Zeilen bzw. Kommas. */
export function liste(text: string): string[] {
  return text
    .split(/[\n,;]+/)
    .map((x) => x.trim())
    .filter(Boolean);
}

/**
 * Verwaltung «Konnektivität» mit dem Recht «Konnektivität einstellen»: Funk mit Medienserver, Transkription, Kanälen
 * und Einstellungen je Einsatztyp (FK-02, FK-11, FK-17) sowie der E-Mail-Alarm mit Postfach, Webhook und Regeln
 * (EM-01 bis EM-08).
 */
@Component({
  selector: 'sw-konnektivitaet',
  imports: [
    AenderungenMelden,
    Zahlbereich,
    TranslocoDirective,
    FormsModule,
    DatePipe,
    Karte,
    Meldung,
    Zielgruppe,
  ],
  providers: [Konfiguration],
  template: `
    <section *transloco="let t">
      <h2>{{ t('konnektivitaet.titel') }}</h2>
      @if (aktion.meldung(); as m) {
        <sw-meldung [art]="m.fehler ? 'fehler' : 'erfolg'" data-test="meldung">{{
          t(m.text)
        }}</sw-meldung>
      }
      @if (fehler(); as f) {
        <sw-meldung>{{ t(f) }}</sw-meldung>
      }

      @if (einstellungen(); as e) {
        <sw-karte [titel]="t('funkverwaltung.titel')">
          <form swAenderungen (ngSubmit)="einstellungenSpeichern(e)" data-test="funk-form">
            <label class="feld zeile">
              <input name="dan" type="checkbox" [(ngModel)]="e.durchsagenAn" />
              {{ t('funkverwaltung.durchsagen_an') }}
            </label>
            <label class="feld">
              {{ t('funkverwaltung.max_sekunden') }}
              <input name="max" type="number" min="5" max="300" [(ngModel)]="e.maxSekunden" />
            </label>
            <label class="feld zeile">
              <input name="mit" type="checkbox" [(ngModel)]="e.mithoeren" />
              {{ t('funkverwaltung.mithoeren') }}
            </label>
            <label class="feld zeile">
              <input name="ohne" type="checkbox" [(ngModel)]="e.sprechenOhneRolle" />
              {{ t('funkverwaltung.sprechen_ohne_rolle') }}
            </label>
            <h3>{{ t('funkverwaltung.medienserver') }}</h3>
            <p class="hinweis">{{ t('funkverwaltung.medienserver_hinweis') }}</p>
            <label class="feld">
              {{ t('funkverwaltung.medien_url') }}
              <input name="murl" [(ngModel)]="e.medienUrl" placeholder="wss://livekit.example.ch" />
            </label>
            <label class="feld">
              {{ t('funkverwaltung.medien_schluessel') }}
              <input name="mkey" [(ngModel)]="e.medienSchluessel" autocomplete="off" />
            </label>
            <label class="feld">
              {{ t('funkverwaltung.medien_geheimnis') }}
              <input
                name="msec"
                type="password"
                autocomplete="new-password"
                [(ngModel)]="e.medienGeheimnis"
                [placeholder]="geheimnisGesetzt() ? t('funkverwaltung.gesetzt') : ''"
              />
            </label>
            <h3>{{ t('funkverwaltung.transkription') }}</h3>
            <label class="feld">
              {{ t('funkverwaltung.transkription_url') }}
              <input
                name="turl"
                [(ngModel)]="e.transkriptionUrl"
                placeholder="https://api.openai.com/v1"
              />
            </label>
            <label class="feld">
              {{ t('funkverwaltung.transkription_modell') }}
              <input name="tmod" [(ngModel)]="e.transkriptionModell" placeholder="whisper-1" />
            </label>
            <label class="feld">
              {{ t('funkverwaltung.transkription_schluessel') }}
              <input
                name="tkey"
                type="password"
                autocomplete="new-password"
                [(ngModel)]="e.transkriptionSchluessel"
                [placeholder]="schluesselGesetzt() ? t('funkverwaltung.gesetzt_loeschen') : ''"
              />
            </label>
            <div class="zeile">
              <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" [disabled]="aktion.laeuft()" (click)="testen('medien')">
                {{ t('funkverwaltung.medien_testen') }}
              </button>
              <button type="button" [disabled]="aktion.laeuft()" (click)="testen('transkription')">
                {{ t('funkverwaltung.transkription_testen') }}
              </button>
            </div>
            @if (test(); as x) {
              <sw-meldung [art]="x.ok ? 'erfolg' : 'fehler'" data-test="test">{{
                x.ok ? t('funkverwaltung.test_ok') : t('fehler.' + (x.meldung ?? 'unbekannt'))
              }}</sw-meldung>
            }
          </form>
        </sw-karte>

        <sw-karte [titel]="t('funkverwaltung.kanaele')">
          <ul class="liste">
            @for (k of funk.value()?.kanaele ?? []; track k.id) {
              <li>
                <span translate="no">{{ k.name }}</span>
                @if (!k.aktiv) {
                  ({{ t('allgemein.inaktiv') }})
                }
                <button class="klein" (click)="kanalBearbeiten(k)">
                  {{ t('allgemein.bearbeiten') }}
                </button>
              </li>
            }
          </ul>
          @if (kanal(); as k) {
            <form swAenderungen (ngSubmit)="kanalSpeichern(k)" data-test="kanal-form">
              <label class="feld">
                {{ t('funkverwaltung.kanal_name') }}
                <input name="kname" maxlength="40" [(ngModel)]="k.name" />
              </label>
              <label class="feld zeile">
                <input name="kaktiv" type="checkbox" [(ngModel)]="k.aktiv" />
                {{ t('allgemein.aktiv') }}
              </label>
              <sw-zielgruppe
                [titel]="t('funkverwaltung.hoeren')"
                [rollen]="rollen()"
                [optionen]="optionen()"
                [(wert)]="k.hoeren!"
              />
              <sw-zielgruppe
                [titel]="t('funkverwaltung.sprechen')"
                [rollen]="rollen()"
                [optionen]="optionen()"
                [(wert)]="k.sprechen!"
              />
              <div class="zeile">
                <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                  {{ t('allgemein.speichern') }}
                </button>
                <button type="button" (click)="kanal.set(null)">
                  {{ t('allgemein.abbrechen') }}
                </button>
              </div>
            </form>
          } @else {
            <button data-test="kanal-neu" (click)="kanalNeu()">
              {{ t('funkverwaltung.kanal_neu') }}
            </button>
          }
        </sw-karte>

        <sw-karte [titel]="t('funkverwaltung.typen')">
          @for (typ of typen(); track typ.id) {
            @if (funkTyp(typ.id); as f) {
              <details>
                <summary translate="no">{{ typ.name }}</summary>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="f.durchsagen" />
                  {{ t('funkverwaltung.durchsagen') }}
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="f.konferenz" />
                  {{ t('funkverwaltung.konferenz') }}
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="f.transkription" />
                  {{ t('funkverwaltung.transkription') }}
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="f.externe" />
                  {{ t('funkverwaltung.externe') }}
                </label>
                <label class="feld">
                  {{ t('funkverwaltung.aufbewahrung') }}
                  <select [(ngModel)]="f.aufbewahrung">
                    @for (a of aufbewahrungen; track a) {
                      <option [value]="a">{{ t('funkverwaltung.aufbewahrung_' + a) }}</option>
                    }
                  </select>
                </label>
                <label class="feld">
                  {{ t('funkverwaltung.stufe') }}
                  <select [(ngModel)]="f.stufe">
                    <option [ngValue]="null">
                      {{ t('funkverwaltung.stufe_wie_nachrichten') }}
                    </option>
                    @for (s of stufen; track s) {
                      <option [ngValue]="s">{{ t('alarmstufe.' + s) }}</option>
                    }
                  </select>
                </label>
                <fieldset>
                  <legend>{{ t('funkverwaltung.kanaele_typ') }}</legend>
                  @for (k of funk.value()?.kanaele ?? []; track k.id) {
                    <label class="zeile">
                      <input
                        type="checkbox"
                        [checked]="f.kanaele.includes(k.id)"
                        (change)="
                          f.kanaele = umschalten(f.kanaele, k.id, !f.kanaele.includes(k.id))
                        "
                      />
                      <span translate="no">{{ k.name }}</span>
                    </label>
                  }
                  <small class="hinweis">{{ t('funkverwaltung.kanaele_typ_hinweis') }}</small>
                </fieldset>
                <button class="primaer" [disabled]="aktion.laeuft()" (click)="typSpeichern(f)">
                  {{ t('allgemein.speichern') }}
                </button>
              </details>
            }
          }
        </sw-karte>
      }

      @if (postfach(); as p) {
        <sw-karte [titel]="t('mailalarm.titel')">
          <p class="hinweis">{{ t('mailalarm.hinweis') }}</p>
          <form swAenderungen (ngSubmit)="postfachSpeichern(p)" data-test="postfach-form">
            <label class="feld zeile">
              <input name="imap" type="checkbox" [(ngModel)]="p.imapAn" />
              {{ t('mailalarm.imap_an') }}
            </label>
            <label class="feld">
              {{ t('mailalarm.host') }}
              <input name="host" [(ngModel)]="p.host" placeholder="mail.example.ch" />
            </label>
            <label class="feld">
              {{ t('mailalarm.port') }}
              <input name="port" type="number" min="1" max="65535" [(ngModel)]="p.port" />
            </label>
            <label class="feld">
              {{ t('mailalarm.sicherheit') }}
              <select name="sich" [(ngModel)]="p.sicherheit">
                <option value="ssl">SSL/TLS</option>
                <option value="starttls">STARTTLS</option>
              </select>
            </label>
            <label class="feld">
              {{ t('mailalarm.benutzer') }}
              <input name="ben" autocomplete="off" [(ngModel)]="p.benutzer" />
            </label>
            <label class="feld">
              {{ t('mailalarm.passwort') }}
              <input
                name="pw"
                type="password"
                autocomplete="new-password"
                [(ngModel)]="p.passwort"
                [placeholder]="
                  mail.value()?.postfach?.passwortGesetzt ? t('funkverwaltung.gesetzt') : ''
                "
              />
            </label>
            <label class="feld">
              {{ t('mailalarm.ordner') }}
              <input name="ord" [(ngModel)]="p.ordner" placeholder="INBOX" />
            </label>
            <label class="feld">
              {{ t('mailalarm.intervall') }}
              <input name="int" type="number" min="30" max="3600" [(ngModel)]="p.intervallS" />
            </label>
            <label class="feld">
              {{ t('mailalarm.max_alter') }}
              <input name="alt" type="number" min="1" max="1440" [(ngModel)]="p.maxAlterMin" />
            </label>
            @if (mail.value()?.postfach; as stand) {
              <p class="hinweis">
                @if (stand.letzterAbruf) {
                  {{ t('mailalarm.letzter_abruf', { zeit: (stand.letzterAbruf | date: 'short') }) }}
                }
                @if (stand.letzterFehler) {
                  · {{ t('fehler.' + stand.letzterFehler) }}
                }
              </p>
            }
            <div class="zeile">
              <button class="primaer" type="submit" [disabled]="aktion.laeuft()">
                {{ t('allgemein.speichern') }}
              </button>
              <button type="button" [disabled]="aktion.laeuft()" (click)="testen('mail')">
                {{ t('mailalarm.testen') }}
              </button>
              <button type="button" [disabled]="aktion.laeuft()" (click)="abrufen()">
                {{ t('mailalarm.abrufen') }}
              </button>
            </div>
          </form>
          <h3>{{ t('mailalarm.webhook') }}</h3>
          <p class="hinweis">{{ t('mailalarm.webhook_hinweis') }}</p>
          <p>
            {{
              t(
                mail.value()?.postfach?.schluesselGesetzt
                  ? 'mailalarm.schluessel_gesetzt'
                  : 'mailalarm.schluessel_fehlt'
              )
            }}
          </p>
          <button
            [disabled]="aktion.laeuft()"
            data-test="schluessel"
            (click)="schluesselErneuern()"
          >
            {{ t('mailalarm.schluessel_neu') }}
          </button>
          @if (schluessel(); as s) {
            <p class="hinweis">{{ t('mailalarm.schluessel_einmal') }}</p>
            <label class="feld">
              {{ t('mailalarm.webhook_adresse') }}
              <input
                readonly
                [value]="adresse('mailalarm/webhook', s)"
                (focus)="$any($event.target).select()"
              />
            </label>
            <label class="feld">
              {{ t('mailalarm.cron_adresse') }}
              <input
                readonly
                [value]="adresse('faelligkeiten/cron', s)"
                (focus)="$any($event.target).select()"
              />
            </label>
          }
        </sw-karte>

        <sw-karte [titel]="t('mailalarm.regeln')">
          @for (typ of typen(); track typ.id) {
            @if (regel(typ.id); as r) {
              <details>
                <summary translate="no">
                  {{ typ.name }}
                  @if (r.an) {
                    ✓
                  }
                </summary>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="r.an" />
                  {{ t('mailalarm.regel_an') }}
                </label>
                <label class="feld">
                  {{ t('mailalarm.absender') }}
                  <textarea rows="2" [(ngModel)]="r.absenderText"></textarea>
                  <small class="hinweis">{{ t('mailalarm.absender_hinweis') }}</small>
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="r.nurBestaetigt" />
                  {{ t('mailalarm.nur_bestaetigt') }}
                </label>
                <label class="feld">
                  {{ t('mailalarm.schluesselwoerter') }}
                  <textarea rows="2" [(ngModel)]="r.woerter"></textarea>
                  <small class="hinweis">{{ t('mailalarm.schluesselwoerter_hinweis') }}</small>
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="r.auchImText" />
                  {{ t('mailalarm.auch_im_text') }}
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="r.mitText" />
                  {{ t('mailalarm.mit_text') }}
                </label>
                <label class="feld zeile">
                  <input type="checkbox" [(ngModel)]="r.pls" />
                  {{ t('mailalarm.pls') }}
                </label>
                <button class="primaer" [disabled]="aktion.laeuft()" (click)="regelSpeichern(r)">
                  {{ t('allgemein.speichern') }}
                </button>
              </details>
            }
          }
        </sw-karte>

        <sw-karte [titel]="t('mailalarm.pruefen')">
          <label class="feld">
            {{ t('mailalarm.absender_einzeln') }}
            <input [(ngModel)]="pruefung.absender" />
          </label>
          <label class="feld">
            {{ t('mailalarm.betreff') }}
            <input [(ngModel)]="pruefung.betreff" />
          </label>
          <label class="feld">
            {{ t('mailalarm.text') }}
            <textarea rows="3" [(ngModel)]="pruefung.text"></textarea>
          </label>
          <details>
            <summary>{{ t('mailalarm.roh') }}</summary>
            <textarea rows="6" [(ngModel)]="pruefung.roh"></textarea>
          </details>
          <button [disabled]="aktion.laeuft()" data-test="pruefen" (click)="pruefen()">
            {{ t('mailalarm.pruefen_los') }}
          </button>
          @if (pruefergebnis(); as e) {
            <p data-test="pruefergebnis">
              {{ t('mailalarm.ergebnis.' + e.ergebnis) }}
              @if (e.einsatztypId) {
                · <span translate="no">{{ typName(e.einsatztypId) }}</span>
              }
              @if (e.laeuft) {
                · {{ t('mailalarm.laeuft_schon') }}
              }
            </p>
            @if (e.meldung) {
              <p translate="no">{{ e.meldung }}</p>
            }
            @if (e.breite !== null && e.breite !== undefined) {
              <p>{{ t('mailalarm.pls_gefunden', { breite: e.breite, laenge: e.laenge }) }}</p>
            }
          }
        </sw-karte>

        <sw-karte [titel]="t('mailalarm.verlauf')">
          <table class="tabelle">
            <tbody>
              @for (v of mail.value()?.verlauf ?? []; track $index) {
                <tr>
                  <td>{{ v.zeit | date: 'short' }}</td>
                  <td translate="no">{{ v.absender }}</td>
                  <td translate="no">{{ v.betreff }}</td>
                  <td>{{ t('mailalarm.weg_' + v.weg) }}</td>
                  <td>{{ t('mailalarm.ergebnis.' + v.ergebnis) }}</td>
                </tr>
              } @empty {
                <tr>
                  <td class="hinweis">{{ t('mailalarm.verlauf_leer') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </sw-karte>
      }
    </section>
  `,
  styles: `
    .liste {
      padding-left: 1.1rem;
    }
    textarea {
      font: inherit;
      font-size: 16px;
      width: 100%;
    }
    .klein {
      font-size: 0.85rem;
      padding: 0.1rem 0.4rem;
      margin-left: 0.5rem;
    }
    details {
      margin: 0.4rem 0;
    }
    h3 {
      margin: 1rem 0 0.3rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Konnektivitaet {
  private readonly api = inject(Api);
  private readonly basis = inject(ApiConfiguration);
  private readonly kontext = inject(OrganisationKontext);
  private readonly konfiguration = inject(Konfiguration);
  protected readonly aktion = new Aktion();
  protected readonly umschalten = umschalten;
  protected readonly aufbewahrungen = AUFBEWAHRUNGEN;
  protected readonly stufen = ALARMSTUFEN;

  private readonly mandant = () => this.kontext.kennung() || undefined;
  protected readonly funk = resource({
    params: this.mandant,
    loader: ({ params: mandant }) => this.api.invoke(funkVerwaltungAbfragen, { mandant }),
  });
  protected readonly mail = resource({
    params: this.mandant,
    loader: ({ params: mandant }) => this.api.invoke(mailalarmAbfragen, { mandant }),
  });

  protected readonly einstellungen = signal<FunkeinstellungenAnfrage | null>(null);
  protected readonly geheimnisGesetzt = computed(
    () => this.funk.value()?.einstellungen.medienGeheimnisGesetzt ?? false,
  );
  protected readonly schluesselGesetzt = computed(
    () => this.funk.value()?.einstellungen.transkriptionSchluesselGesetzt ?? false,
  );
  protected readonly kanal = signal<KanalEntwurf | null>(null);
  private readonly typEntwuerfe = signal<Record<string, FunkTypDto>>({});
  protected readonly postfach = signal<MailpostfachAnfrage | null>(null);
  private readonly regelEntwuerfe = signal<Record<string, RegelEntwurf>>({});
  protected readonly test = signal<VerbindungstestDto | null>(null);
  protected readonly schluessel = signal<string | null>(null);
  protected readonly pruefergebnis = signal<MailpruefungDto | null>(null);
  protected pruefung: MailpruefungAnfrage = { absender: '', betreff: '', text: '', roh: '' };

  protected readonly rollen = computed(() =>
    (this.konfiguration.daten.value()?.spezialrollen ?? []).filter((r) => r.aktiv),
  );
  protected readonly optionen = computed(() =>
    (this.konfiguration.daten.value()?.einrueckoptionen ?? []).filter((o) => o.aktiv),
  );
  protected readonly typen = computed(() =>
    (this.konfiguration.daten.value()?.einsatztypen ?? []).filter((t) => t.aktiv),
  );
  protected readonly fehler = computed(() => {
    const e = this.funk.error() ?? this.mail.error();
    return e ? fehlerSchluessel(e) : null;
  });

  constructor() {
    effect(() => {
      const f = this.funk.value();
      if (f) {
        const e = f.einstellungen;
        this.einstellungen.set({
          durchsagenAn: e.durchsagenAn,
          maxSekunden: e.maxSekunden,
          mithoeren: e.mithoeren,
          sprechenOhneRolle: e.sprechenOhneRolle,
          medienUrl: e.medienUrl,
          medienSchluessel: e.medienSchluessel,
          medienGeheimnis: '',
          transkriptionUrl: e.transkriptionUrl,
          transkriptionModell: e.transkriptionModell,
          transkriptionSchluessel: '',
        });
        this.typEntwuerfe.set(
          Object.fromEntries(f.typen.map((t) => [t.einsatztypId, structuredClone(t)])),
        );
      }
    });
    effect(() => {
      const m = this.mail.value();
      if (m) {
        const p = m.postfach;
        this.postfach.set({
          imapAn: p.imapAn,
          host: p.host,
          port: p.port,
          sicherheit: p.sicherheit,
          benutzer: p.benutzer,
          passwort: '',
          ordner: p.ordner,
          intervallS: p.intervallS,
          maxAlterMin: p.maxAlterMin,
        });
        this.regelEntwuerfe.set(
          Object.fromEntries(
            m.regeln.map((r) => [
              r.einsatztypId,
              {
                ...structuredClone(r),
                woerter: r.schluesselwoerter.join('\n'),
                absenderText: r.absender.join('\n'),
              },
            ]),
          ),
        );
      }
    });
  }

  /** Funk eines Einsatztyps; ohne gespeicherten Eintrag die Vorgaben. */
  protected funkTyp(typId: string): FunkTypDto {
    const e = this.typEntwuerfe();
    if (!e[typId]) {
      e[typId] = {
        einsatztypId: typId,
        konferenz: true,
        durchsagen: true,
        transkription: false,
        externe: false,
        kanaele: [],
        aufbewahrung: 'beides',
        stufe: null,
      };
    }
    return e[typId];
  }

  protected regel(typId: string): RegelEntwurf {
    const e = this.regelEntwuerfe();
    if (!e[typId]) {
      e[typId] = {
        einsatztypId: typId,
        an: false,
        schluesselwoerter: [],
        auchImText: false,
        absender: [],
        nurBestaetigt: false,
        mitText: false,
        pls: true,
        gruppen: [],
        woerter: '',
        absenderText: '',
      };
    }
    return e[typId];
  }

  protected typName(id: string): string {
    return this.typen().find((t) => t.id === id)?.name ?? '?';
  }

  protected adresse(pfad: string, schluessel: string): string {
    const basis = this.basis.rootUrl || location.origin;
    return `${basis}/api/t/${encodeURIComponent(this.kontext.kennung())}/${pfad}?schluessel=${encodeURIComponent(schluessel)}`;
  }

  private get m(): string {
    return this.kontext.kennung();
  }

  protected async einstellungenSpeichern(e: FunkeinstellungenAnfrage): Promise<void> {
    const body: FunkeinstellungenAnfrage = {
      ...e,
      maxSekunden: Number(e.maxSekunden),
      medienUrl: leer(e.medienUrl),
      medienSchluessel: leer(e.medienSchluessel),
      medienGeheimnis: leer(e.medienGeheimnis),
      transkriptionUrl: leer(e.transkriptionUrl),
      transkriptionModell: leer(e.transkriptionModell),
      transkriptionSchluessel: leer(e.transkriptionSchluessel),
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(funkeinstellungenAendern, { mandant: this.m, body }),
      )
    ) {
      this.funk.reload();
    }
  }

  protected async testen(art: 'medien' | 'transkription' | 'mail'): Promise<void> {
    this.test.set(null);
    await this.aktion.ausfuehren(null, async () => {
      const fn =
        art === 'medien'
          ? medienserverTesten
          : art === 'transkription'
            ? transkriptionTesten
            : mailpostfachTesten;
      this.test.set(await this.api.invoke(fn, { mandant: this.m }));
    });
    if (art === 'mail' && this.test()) {
      const x = this.test()!;
      this.aktion.meldung.set({
        text: x.ok ? 'mailalarm.test_ok' : 'fehler.' + (x.meldung ?? 'unbekannt'),
        fehler: !x.ok,
      });
      this.test.set(null);
    }
  }

  protected kanalNeu(): void {
    const alle = { alle: true, leitung: false, rollen: [], optionen: [] };
    this.kanal.set({ id: null, name: '', aktiv: true, hoeren: alle, sprechen: { ...alle } });
  }

  protected kanalBearbeiten(k: KanalEntwurf | ({ id: string } & KanalAnfrage)): void {
    this.kanal.set(structuredClone({ ...k, id: k.id }) as KanalEntwurf);
  }

  protected async kanalSpeichern(k: KanalEntwurf): Promise<void> {
    const body: KanalAnfrage = {
      name: k.name,
      aktiv: k.aktiv,
      hoeren: k.hoeren,
      sprechen: k.sprechen,
    };
    const ok = await this.aktion.ausfuehren('organisation.gespeichert', () =>
      k.id
        ? this.api.invoke(kanalAendern, { mandant: this.m, kanalId: k.id, body })
        : this.api.invoke(kanalAnlegen, { mandant: this.m, body }),
    );
    if (ok) {
      this.kanal.set(null);
      this.funk.reload();
    }
  }

  protected async typSpeichern(f: FunkTypDto): Promise<void> {
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(funkTypAendern, { mandant: this.m, typId: f.einsatztypId, body: f }),
      )
    ) {
      this.funk.reload();
    }
  }

  protected async postfachSpeichern(p: MailpostfachAnfrage): Promise<void> {
    const body: MailpostfachAnfrage = {
      ...p,
      host: leer(p.host),
      benutzer: leer(p.benutzer),
      passwort: leer(p.passwort),
      ordner: leer(p.ordner),
      port: Number(p.port),
      intervallS: Number(p.intervallS),
      maxAlterMin: Number(p.maxAlterMin),
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(mailpostfachAendern, { mandant: this.m, body }),
      )
    ) {
      this.mail.reload();
    }
  }

  protected async abrufen(): Promise<void> {
    await this.aktion.ausfuehren(null, async () => {
      const r = await this.api.invoke(mailpostfachAbrufen, { mandant: this.m });
      this.aktion.meldung.set(
        r.fehler
          ? { text: 'fehler.' + r.fehler, fehler: true }
          : { text: 'mailalarm.abgerufen', fehler: false },
      );
    });
    this.mail.reload();
  }

  protected async schluesselErneuern(): Promise<void> {
    await this.aktion.ausfuehren(null, async () => {
      const s = await this.api.invoke(mailschluesselErneuern, { mandant: this.m });
      this.schluessel.set(s.schluessel);
    });
    this.mail.reload();
  }

  protected async regelSpeichern(r: RegelEntwurf): Promise<void> {
    const body: MailregelDto = {
      einsatztypId: r.einsatztypId,
      an: r.an,
      schluesselwoerter: liste(r.woerter),
      auchImText: r.auchImText,
      absender: liste(r.absenderText),
      nurBestaetigt: r.nurBestaetigt,
      mitText: r.mitText,
      pls: r.pls,
      gruppen: r.gruppen,
    };
    if (
      await this.aktion.ausfuehren('organisation.gespeichert', () =>
        this.api.invoke(mailregelAendern, { mandant: this.m, typId: r.einsatztypId, body }),
      )
    ) {
      this.mail.reload();
    }
  }

  protected async pruefen(): Promise<void> {
    this.pruefergebnis.set(null);
    const p = this.pruefung;
    await this.aktion.ausfuehren(null, async () =>
      this.pruefergebnis.set(
        await this.api.invoke(mailPruefen, {
          mandant: this.m,
          body: {
            roh: leer(p.roh),
            absender: leer(p.absender),
            betreff: p.betreff ?? '',
            text: p.text ?? '',
          },
        }),
      ),
    );
  }
}
