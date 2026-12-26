import {
  EnvironmentProviders,
  inject,
  isDevMode,
  provideAppInitializer,
  Provider,
} from '@angular/core';
import { provideTransloco } from '@jsverse/transloco';

import { availableLanguages, defaultLanguage } from './available-languages';
import { LanguageService } from './language.service';
import { TranslationLoader } from './translation.loader';

export function provideAppTransloco(): (Provider | EnvironmentProviders)[] {
  return [
    provideTransloco({
      config: {
        availableLangs: availableLanguages.map((language) => language.code),
        defaultLang: defaultLanguage,
        fallbackLang: defaultLanguage,
        missingHandler: { useFallbackTranslation: true },
        reRenderOnLangChange: true,
        prodMode: !isDevMode(),
      },
      loader: TranslationLoader,
    }),
    provideAppInitializer(() => inject(LanguageService).activateInitial()),
  ];
}
