import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { MonatDto } from '../../core/api/generiert/models/monat-dto';
import { Art, Zeitraum, monatMax } from './statistik-werte';

/** Filter nach Zeitraum, Art und Einsatztyp (LO-02, LO-05, LO-06). */
@Component({
  selector: 'sw-statistik-filter',
  imports: [TranslocoDirective, FormsModule],
  template: `
    <div class="filter" *transloco="let t">
      <label>
        {{ t('statistik.zeitraum') }}
        <select
          [ngModel]="zeitraum().art"
          (ngModelChange)="zeitraumArt($event)"
          data-test="statistik-zeitraum"
        >
          <option value="gesamt">{{ t('statistik.gesamt') }}</option>
          <option value="jahr">{{ t('statistik.jahr') }}</option>
          <option value="bereich">{{ t('statistik.bereich') }}</option>
        </select>
      </label>
      @if (jahrWahl(); as j) {
        <label>
          {{ t('statistik.jahr') }}
          <select
            [ngModel]="j.jahr"
            (ngModelChange)="zeitraum.set({ art: 'jahr', jahr: +$event })"
            data-test="statistik-jahr"
          >
            @for (y of jahre; track y) {
              <option [ngValue]="y">{{ y }}</option>
            }
          </select>
        </label>
      }
      @if (bereichWahl(); as b) {
        <label>
          {{ t('statistik.von') }}
          <input
            type="date"
            [ngModel]="b.von"
            (ngModelChange)="zeitraum.set({ art: 'bereich', von: $event, bis: b.bis })"
          />
        </label>
        <label>
          {{ t('statistik.bis') }}
          <input
            type="date"
            [ngModel]="b.bis"
            (ngModelChange)="zeitraum.set({ art: 'bereich', von: b.von, bis: $event })"
          />
        </label>
      }
      <label>
        {{ t('statistik.art') }}
        <select [ngModel]="art()" (ngModelChange)="art.set($event)" data-test="statistik-art">
          <option value="alle">{{ t('statistik.art_alle') }}</option>
          <option value="einsatz">{{ t('statistik.art_einsatz') }}</option>
          <option value="uebung">{{ t('statistik.art_uebung') }}</option>
        </select>
      </label>
      @if (typen().length) {
        <label>
          {{ t('statistik.typ') }}
          <select [ngModel]="typ()" (ngModelChange)="typ.set($event)" data-test="statistik-typ">
            <option value="">{{ t('statistik.alle_typen') }}</option>
            @for (ty of typen(); track ty.id) {
              <option [value]="ty.id" translate="no">{{ ty.name }}</option>
            }
          </select>
        </label>
      }
    </div>
  `,
  styles: `
    .filter {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem 1rem;
      align-items: end;
      margin-bottom: 1rem;
    }
    label {
      display: flex;
      flex-direction: column;
      gap: 0.25rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatistikFilterFelder {
  readonly zeitraum = model<Zeitraum>({ art: 'gesamt' });
  readonly art = model<Art>('alle');
  readonly typ = model('');
  readonly typen = input<readonly { id: string; name: string }[]>([]);

  protected readonly jahrWahl = computed(() => {
    const z = this.zeitraum();
    return z.art === 'jahr' ? z : null;
  });
  protected readonly bereichWahl = computed(() => {
    const z = this.zeitraum();
    return z.art === 'bereich' ? z : null;
  });
  protected readonly jahre = Array.from({ length: 10 }, (_, i) => new Date().getFullYear() - i);

  protected zeitraumArt(art: Zeitraum['art']): void {
    const heute = new Date();
    this.zeitraum.set(
      art === 'jahr'
        ? { art, jahr: heute.getFullYear() }
        : art === 'bereich'
          ? { art, von: `${heute.getFullYear()}-01-01`, bis: heute.toISOString().slice(0, 10) }
          : { art },
    );
  }
}

/** Teilnahmen pro Monat als Balken, Einsätze und Übungen gestapelt (LO-05, LO-06). */
@Component({
  selector: 'sw-monatsbalken',
  imports: [TranslocoDirective],
  template: `
    @if (monate().length) {
      <div
        class="balken"
        *transloco="let t"
        data-test="monatsbalken"
        role="img"
        [attr.aria-label]="t('statistik.pro_monat')"
      >
        @for (m of monate(); track m.monat) {
          <div class="spalte" [title]="m.monat + ': ' + +m.einsaetze + ' / ' + +m.uebungen">
            <div class="stapel">
              <span class="uebung" [style.height.%]="(+m.uebungen / max()) * 100"></span>
              <span class="einsatz" [style.height.%]="(+m.einsaetze / max()) * 100"></span>
            </div>
            <small>{{ m.monat.slice(2) }}</small>
          </div>
        }
      </div>
      <p class="legende" *transloco="let t">
        <span class="einsatz"></span>{{ t('statistik.art_einsatz') }} <span class="uebung"></span
        >{{ t('statistik.art_uebung') }}
      </p>
    }
  `,
  styles: `
    .balken {
      display: flex;
      align-items: end;
      gap: 2px;
      height: 8rem;
      overflow-x: auto;
      padding-bottom: 0.25rem;
    }
    .spalte {
      display: flex;
      flex-direction: column;
      align-items: center;
      min-width: 1.8rem;
      height: 100%;
    }
    .stapel {
      flex: 1;
      width: 1.2rem;
      display: flex;
      flex-direction: column;
      justify-content: end;
    }
    .einsatz {
      background: var(--ok);
    }
    .uebung {
      background: var(--ex);
    }
    small {
      font-size: 0.7rem;
    }
    .legende span {
      display: inline-block;
      width: 0.8rem;
      height: 0.8rem;
      margin: 0 0.3rem 0 0.8rem;
      vertical-align: middle;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Monatsbalken {
  readonly monate = input<readonly MonatDto[]>([]);
  protected readonly max = computed(() => monatMax(this.monate()));
}
