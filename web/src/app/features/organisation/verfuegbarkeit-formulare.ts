import { AenderungenMelden } from '../../shared/verwaltung/aenderungen';
import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { SitzungService } from '../../core/anmeldung/sitzung.service';
import { AbwesenheitDto } from '../../core/api/generiert/models/abwesenheit-dto';
import { AbwesenheitSpeichernAnfrage } from '../../core/api/generiert/models/abwesenheit-speichern-anfrage';
import { RegelDto } from '../../core/api/generiert/models/regel-dto';
import { RegelSpeichernAnfrage } from '../../core/api/generiert/models/regel-speichern-anfrage';
import { leer } from '../../shared/aktion/aktion';

/** Wochentage als Bits wie im Server: Montag = 1 … Sonntag = 64. */
export const WOCHENTAGE = [0, 1, 2, 3, 4, 5, 6] as const;

/** Wert für <input type="datetime-local"> in Ortszeit. */
export function lokal(iso: string | null | undefined): string {
  if (!iso) {
    return '';
  }
  const d = new Date(iso);
  const z = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${z(d.getMonth() + 1)}-${z(d.getDate())}T${z(d.getHours())}:${z(d.getMinutes())}`;
}

/** Eingabe aus <input type="datetime-local"> als ISO-Zeitpunkt. */
export function iso(wert: string): string | null {
  return wert ? new Date(wert).toISOString() : null;
}

/**
 * Auswahl, in welchen Organisationen ein Eintrag gilt (Abwesenheiten und Regeln sind je Konto, ADR 0017):
 * leer = in allen. Nur für eigene Einträge; die Verwaltung erfasst immer nur für ihre Organisation.
 */
@Component({
  selector: 'sw-geltung',
  imports: [AenderungenMelden, TranslocoDirective],
  template: `
    @if (organisationen().length > 1) {
      <fieldset *transloco="let t">
        <legend>{{ t('verfuegbarkeit.gilt_in') }}</legend>
        <label class="feld zeile">
          <input type="radio" [checked]="!auswahl().length" (change)="auswahl.set([])" />
          {{ t('verfuegbarkeit.alle_organisationen') }}
        </label>
        @for (o of organisationen(); track o.id) {
          <label class="feld zeile">
            <input
              type="checkbox"
              [checked]="auswahl().includes(o.id)"
              (change)="umschalten(o.id, $any($event.target).checked)"
            />
            <span translate="no">{{ o.name }}</span>
          </label>
        }
      </fieldset>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Geltung implements OnInit {
  private readonly sitzung = inject(SitzungService);
  /** Bisherige Wahl beim Ändern. */
  readonly start = input<string[]>([]);
  readonly auswahl = signal<string[]>([]);

  ngOnInit(): void {
    this.auswahl.set([...this.start()]);
  }

  protected readonly organisationen = computed(
    () => this.sitzung.ich()?.organisationen.filter((o) => !o.eingeladen) ?? [],
  );

  protected umschalten(id: string, an: boolean): void {
    this.auswahl.update((l) => (an ? [...l, id] : l.filter((x) => x !== id)));
  }
}

/** Abwesenheit oder ausgesetzte Einsatzfähigkeit erfassen oder ändern (EI-19, EI-20). */
@Component({
  selector: 'sw-abwesenheit-form',
  imports: [TranslocoDirective, FormsModule, Geltung],
  template: `
    <form
      swAenderungen
      *transloco="let t"
      (ngSubmit)="senden(geltung)"
      data-test="abwesenheit-form"
    >
      <fieldset>
        <legend>{{ t('verfuegbarkeit.art') }}</legend>
        <label class="feld zeile">
          <input type="radio" name="art" value="abwesend" [(ngModel)]="art" />
          {{ t('verfuegbarkeit.abwesend') }}
        </label>
        <label class="feld zeile">
          <input type="radio" name="art" value="ausgesetzt" [(ngModel)]="art" />
          {{ t('verfuegbarkeit.ausgesetzt') }}
        </label>
      </fieldset>
      <label class="feld">
        {{ t('verfuegbarkeit.von') }}
        <input name="von" type="datetime-local" [(ngModel)]="von" required />
      </label>
      <label class="feld">
        {{ t('verfuegbarkeit.bis') }}
        <input name="bis" type="datetime-local" [(ngModel)]="bis" />
        <span class="hinweis">{{ t('verfuegbarkeit.bis_leer') }}</span>
      </label>
      <label class="feld">
        {{ t('verfuegbarkeit.bemerkung') }}
        <input name="bemerkung" [(ngModel)]="bemerkung" maxlength="500" />
      </label>
      <sw-geltung #geltung [start]="wert()?.mandanten ?? []" [hidden]="!eigene()" />
      <div class="knoepfe">
        <button class="haupt" type="submit" [disabled]="gesperrt()">
          {{ t('allgemein.speichern') }}
        </button>
        <button type="button" (click)="abbrechen.emit()">{{ t('allgemein.abbrechen') }}</button>
      </div>
    </form>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AbwesenheitForm implements OnInit {
  readonly wert = input<AbwesenheitDto | null>(null);
  /** Eigene Abwesenheit: Wahl der Organisationen anbieten. */
  readonly eigene = input(false);
  readonly gesperrt = input(false);
  readonly speichern = output<AbwesenheitSpeichernAnfrage>();
  readonly abbrechen = output<void>();

  protected readonly art = signal('abwesend');
  protected readonly von = signal(lokal(new Date().toISOString()));
  protected readonly bis = signal('');
  protected readonly bemerkung = signal('');

  ngOnInit(): void {
    const w = this.wert();
    if (w) {
      this.art.set(w.art);
      this.von.set(lokal(w.von));
      this.bis.set(lokal(w.bis));
      this.bemerkung.set(w.bemerkung ?? '');
    }
  }

  protected senden(geltung: Geltung): void {
    this.speichern.emit({
      art: this.art(),
      von: iso(this.von()) ?? new Date().toISOString(),
      bis: iso(this.bis()),
      bemerkung: leer(this.bemerkung()),
      mandanten: this.eigene() ? geltung.auswahl() : null,
    });
  }
}

/** Regelmässige Einsatzzeit oder regelmässig ausgesetzt (EI-38, EI-39). */
@Component({
  selector: 'sw-regel-form',
  imports: [TranslocoDirective, FormsModule, Geltung],
  template: `
    <form swAenderungen *transloco="let t" (ngSubmit)="senden(geltung)" data-test="regel-form">
      <fieldset>
        <legend>{{ t('verfuegbarkeit.art') }}</legend>
        <label class="feld zeile">
          <input type="radio" name="art" value="einsatzzeit" [(ngModel)]="art" />
          {{ t('verfuegbarkeit.einsatzzeit') }}
        </label>
        <label class="feld zeile">
          <input type="radio" name="art" value="ausgesetzt" [(ngModel)]="art" />
          {{ t('verfuegbarkeit.regel_ausgesetzt') }}
        </label>
      </fieldset>
      <fieldset>
        <legend>{{ t('verfuegbarkeit.wochentage') }}</legend>
        <div class="knoepfe">
          @for (tag of wochentage; track tag) {
            <label class="feld zeile">
              <input type="checkbox" [checked]="hatTag(tag)" (change)="tagUmschalten(tag)" />
              {{ t('wochentag.' + tag) }}
            </label>
          }
        </div>
      </fieldset>
      <label class="feld zeile">
        <input name="ganz" type="checkbox" [(ngModel)]="ganzerTag" />
        {{ t('verfuegbarkeit.ganzer_tag') }}
      </label>
      @if (!ganzerTag()) {
        <div class="knoepfe">
          <label class="feld">
            {{ t('verfuegbarkeit.von') }}
            <input name="von" type="time" [(ngModel)]="von" required />
          </label>
          <label class="feld">
            {{ t('verfuegbarkeit.bis') }}
            <input name="bis" type="time" [(ngModel)]="bis" required />
          </label>
        </div>
        <p class="hinweis">{{ t('verfuegbarkeit.ueber_mitternacht') }}</p>
      }
      <label class="feld">
        {{ t('verfuegbarkeit.bemerkung') }}
        <input name="bemerkung" [(ngModel)]="bemerkung" maxlength="200" />
      </label>
      <sw-geltung #geltung [start]="wert()?.mandanten ?? []" [hidden]="!eigene()" />
      <div class="knoepfe">
        <button class="haupt" type="submit" [disabled]="gesperrt() || !tage()">
          {{ t('allgemein.speichern') }}
        </button>
        <button type="button" (click)="abbrechen.emit()">{{ t('allgemein.abbrechen') }}</button>
      </div>
    </form>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RegelForm implements OnInit {
  readonly wert = input<RegelDto | null>(null);
  readonly eigene = input(false);
  readonly gesperrt = input(false);
  readonly speichern = output<RegelSpeichernAnfrage>();
  readonly abbrechen = output<void>();

  protected readonly wochentage = WOCHENTAGE;
  protected readonly art = signal('einsatzzeit');
  protected readonly tage = signal(31);
  protected readonly ganzerTag = signal(false);
  protected readonly von = signal('18:00');
  protected readonly bis = signal('22:00');
  protected readonly bemerkung = signal('');

  protected hatTag(tag: number): boolean {
    return (this.tage() & (1 << tag)) !== 0;
  }

  protected tagUmschalten(tag: number): void {
    this.tage.update((t) => t ^ (1 << tag));
  }

  ngOnInit(): void {
    const w = this.wert();
    if (w) {
      this.art.set(w.art);
      this.tage.set(Number(w.tage));
      this.ganzerTag.set(!w.von);
      this.von.set(w.von ?? '18:00');
      this.bis.set(w.bis ?? '22:00');
      this.bemerkung.set(w.bemerkung ?? '');
    }
  }

  protected senden(geltung: Geltung): void {
    this.speichern.emit({
      art: this.art(),
      tage: this.tage(),
      von: this.ganzerTag() ? null : this.von(),
      bis: this.ganzerTag() ? null : this.bis(),
      bemerkung: leer(this.bemerkung()),
      mandanten: this.eigene() ? geltung.auswahl() : null,
    });
  }
}

/** Kurztext einer Regel: Wochentage und Zeit. */
@Component({
  selector: 'sw-regel-text',
  imports: [TranslocoDirective],
  template: `<ng-container *transloco="let t"
    >{{
      t(
        regel().art === 'einsatzzeit'
          ? 'verfuegbarkeit.einsatzzeit'
          : 'verfuegbarkeit.regel_ausgesetzt'
      )
    }}:
    @for (tag of tage(); track tag; let letzter = $last) {
      {{ t('wochentag.' + tag) }}{{ letzter ? '' : ',' }}
    }
    {{ regel().von ? regel().von + '–' + regel().bis : t('verfuegbarkeit.ganzer_tag') }}
    @if (regel().bemerkung) {
      <span class="hinweis" translate="no">· {{ regel().bemerkung }}</span>
    }
  </ng-container>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RegelText {
  readonly regel = input.required<RegelDto>();
  protected readonly tage = computed(() =>
    WOCHENTAGE.filter((t) => Number(this.regel().tage) & (1 << t)),
  );
}

/** Stand der Einsatzfähigkeit als Kennzeichnung. */
@Component({
  selector: 'sw-stand',
  imports: [TranslocoDirective, DatePipe],
  template: `<span
    *transloco="let t"
    class="chip"
    [class.gut]="einsatzfaehig()"
    [class.schlecht]="!einsatzfaehig()"
    >{{ t(einsatzfaehig() ? 'verfuegbarkeit.einsatzfaehig' : 'verfuegbarkeit.grund.' + grund()) }}
    @if (bis()) {
      {{ t('verfuegbarkeit.bis_kurz') }} {{ bis() | date: 'EE dd.MM. HH:mm' }}
    }
  </span>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Stand {
  readonly einsatzfaehig = input.required<boolean>();
  readonly grund = input<string | null>(null);
  readonly bis = input<string | null>(null);
}
