import { Directive, ElementRef, Renderer2, effect, inject, input } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

/**
 * Zahlenfelder mit Einheit, erlaubtem Bereich und Standard (VW-12): hängt unter dem Feld einen
 * kurzen Hinweis an, gebildet aus `min`, `max` und den optionalen Angaben `swEinheit` und `swStandard`.
 */
// Gilt bewusst für alle Zahlenfelder mit Bereich in den importierenden Bereichen (VW-12).
// eslint-disable-next-line @angular-eslint/directive-selector
@Directive({ selector: 'input[type=number][min][max]' })
export class Zahlbereich {
  readonly swEinheit = input<string>();
  readonly swStandard = input<number | string>();
  private readonly el = inject<ElementRef<HTMLInputElement>>(ElementRef);
  private readonly r = inject(Renderer2);
  private readonly t = inject(TranslocoService);
  private hinweis: HTMLElement | null = null;

  constructor() {
    effect(() => {
      const einheit = this.swEinheit();
      const standard = this.swStandard();
      const i = this.el.nativeElement;
      const text = zahlHinweis(
        i.getAttribute('min'),
        i.getAttribute('max'),
        einheit,
        standard,
        (k, p) => this.t.translate(k, p),
      );
      if (!this.hinweis) {
        this.hinweis = this.r.createElement('small');
        this.r.addClass(this.hinweis, 'zahlbereich');
        this.r.insertBefore(i.parentNode, this.hinweis, i.nextSibling);
      }
      this.r.setProperty(this.hinweis, 'textContent', text);
    });
  }
}

/** Text des Hinweises, z. B. «0–200 m · Standard 50». */
export function zahlHinweis(
  min: string | null,
  max: string | null,
  einheit: string | undefined,
  standard: number | string | undefined,
  t: (k: string, p?: Record<string, unknown>) => string,
): string {
  const bereich = `${min ?? ''}–${max ?? ''}${einheit ? ' ' + einheit : ''}`;
  return standard === undefined || standard === ''
    ? bereich
    : `${bereich} · ${t('allgemein.standard', { wert: standard })}`;
}
