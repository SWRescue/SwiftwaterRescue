import { DestroyRef, Directive, Injectable, computed, inject, signal } from '@angular/core';
import { NgForm } from '@angular/forms';
import { CanDeactivateFn } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';

/**
 * Ungespeicherte Änderungen der Verwaltung (VW-11): Formulare mit `swAenderungen` melden sich hier,
 * solange sie geändert und nicht gespeichert sind. Die Leiste zeigt «Ungespeicherte Änderungen»,
 * beim Wechsel des Bereichs und beim Schliessen der Seite fragt die Verwaltung nach.
 */
@Injectable({ providedIn: 'root' })
export class Aenderungen {
  private readonly geaendert = signal<ReadonlySet<object>>(new Set());
  readonly offen = computed(() => this.geaendert().size > 0);

  constructor() {
    if (typeof window !== 'undefined') {
      window.addEventListener('beforeunload', (e) => {
        if (this.offen()) {
          e.preventDefault();
        }
      });
    }
  }

  setzen(quelle: object, geaendert: boolean): void {
    const jetzt = this.geaendert();
    if (jetzt.has(quelle) === geaendert) {
      return;
    }
    const neu = new Set(jetzt);
    if (geaendert) {
      neu.add(quelle);
    } else {
      neu.delete(quelle);
    }
    this.geaendert.set(neu);
  }

  /** Verwirft alle Meldungen, z. B. nachdem die Person dem Verlassen zugestimmt hat. */
  verwerfen(): void {
    this.geaendert.set(new Set());
  }
}

/** Meldet ein Formular bei geänderten, ungespeicherten Werten; nach dem Absenden gilt es als gespeichert. */
@Directive({
  selector: 'form[swAenderungen]',
  host: { '(ngSubmit)': 'gespeichert()', '[class.geaendert]': 'form.dirty' },
})
export class AenderungenMelden {
  protected readonly form = inject(NgForm, { self: true });
  private readonly aenderungen = inject(Aenderungen);

  constructor() {
    const abo = this.form.form.valueChanges.subscribe(() =>
      this.aenderungen.setzen(this, !!this.form.dirty),
    );
    inject(DestroyRef).onDestroy(() => {
      abo.unsubscribe();
      this.aenderungen.setzen(this, false);
    });
  }

  protected gespeichert(): void {
    this.form.form.markAsPristine();
    this.aenderungen.setzen(this, false);
  }
}

/** Rückfrage als eigener Dialog (keine Browser-Rückfrage); `true`, wenn die Person bestätigt. */
export function rueckfrage(frage: string, ja: string, nein: string): Promise<boolean> {
  return new Promise((fertig) => {
    const d = document.createElement('dialog');
    d.className = 'rueckfrage';
    d.setAttribute('data-test', 'rueckfrage');
    const p = document.createElement('p');
    p.textContent = frage;
    const k = document.createElement('div');
    k.className = 'knoepfe';
    const bJa = document.createElement('button');
    bJa.type = 'button';
    bJa.className = 'gefahr';
    bJa.textContent = ja;
    bJa.setAttribute('data-test', 'rueckfrage-ja');
    const bNein = document.createElement('button');
    bNein.type = 'button';
    bNein.textContent = nein;
    k.append(bNein, bJa);
    d.append(p, k);
    const ende = (w: boolean) => {
      d.close();
      d.remove();
      fertig(w);
    };
    bJa.addEventListener('click', () => ende(true));
    bNein.addEventListener('click', () => ende(false));
    d.addEventListener('cancel', (e) => {
      e.preventDefault();
      ende(false);
    });
    document.body.append(d);
    if (typeof d.showModal === 'function') {
      d.showModal();
    } else {
      d.setAttribute('open', '');
    }
  });
}

/** Guard für die Bereiche der Verwaltung: fragt bei ungespeicherten Änderungen nach (VW-11). */
export const aenderungenVerlassen: CanDeactivateFn<unknown> = async () => {
  const aenderungen = inject(Aenderungen);
  if (!aenderungen.offen()) {
    return true;
  }
  const t = inject(TranslocoService);
  const ok = await rueckfrage(
    t.translate('verwaltung_aenderungen.frage'),
    t.translate('verwaltung_aenderungen.verwerfen'),
    t.translate('verwaltung_aenderungen.bleiben'),
  );
  if (ok) {
    aenderungen.verwerfen();
  }
  return ok;
};
