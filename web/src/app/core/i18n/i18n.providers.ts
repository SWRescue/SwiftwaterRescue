import { isDevMode } from '@angular/core';
import { provideTransloco } from '@jsverse/transloco';
import { SPRACHEN, STANDARDSPRACHE, startSprache } from './sprachen';
import { TranslocoHttpLoader } from './transloco-loader';

export function provideI18n() {
  return provideTransloco({
    config: {
      availableLangs: [...SPRACHEN],
      defaultLang: startSprache(),
      // Fehlt ein Text, erscheint der deutsche statt des Schlüssels.
      fallbackLang: STANDARDSPRACHE,
      missingHandler: { useFallbackTranslation: true, logMissingKey: isDevMode() },
      reRenderOnLangChange: true,
      prodMode: !isDevMode(),
    },
    loader: TranslocoHttpLoader,
  });
}
