import { registerLocaleData } from '@angular/common';
import deCH from '@angular/common/locales/de-CH';
import enCH from '@angular/common/locales/en-CH';
import frCH from '@angular/common/locales/fr-CH';
import itCH from '@angular/common/locales/it-CH';
import { LOCALE_ID, Provider } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

registerLocaleData(deCH);
registerLocaleData(enCH);
registerLocaleData(frCH);
registerLocaleData(itCH);

/** Gebietsschema (Datum, Zahlen) zur Sprache der Oberfläche (ML-05); Schweizer Formate. */
export function gebietsschema(sprache: string): string {
  switch (sprache) {
    case 'en':
      return 'en-CH';
    case 'fr':
      return 'fr-CH';
    case 'it':
      return 'it-CH';
    default:
      return 'de-CH';
  }
}

/**
 * LOCALE_ID, die der aktiven Sprache folgt: Angular liest sie in DatePipe und DecimalPipe als Zeichenkette, die
 * Unterklasse von String liefert dabei jedes Mal das aktuelle Gebietsschema.
 */
class AktivesGebietsschema extends String {
  constructor(private readonly transloco: TranslocoService) {
    super('de-CH');
  }
  override toString(): string {
    return gebietsschema(this.transloco.getActiveLang());
  }
  override valueOf(): string {
    return this.toString();
  }
}

export function provideGebietsschema(): Provider {
  return {
    provide: LOCALE_ID,
    useFactory: (t: TranslocoService) => new AktivesGebietsschema(t),
    deps: [TranslocoService],
  };
}
