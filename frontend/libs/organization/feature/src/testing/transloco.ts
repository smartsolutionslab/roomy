import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';

import { ModuleWithProviders } from '@angular/core';
import { Translation, TranslocoTestingModule } from '@jsverse/transloco';

const appTexts = resolve(import.meta.dirname, '../../../../../apps/web/public/i18n');

// Only the scopes of this library, so that a component using a text of another one fails its test.
function textsIn(language: 'en' | 'de'): Translation {
  const { organization, shared } = JSON.parse(
    readFileSync(resolve(appTexts, `${language}.json`), 'utf8'),
  );
  return { organization, shared };
}

export function importOrganizationTestTransloco(): ModuleWithProviders<TranslocoTestingModule> {
  return TranslocoTestingModule.forRoot({
    langs: { en: textsIn('en'), de: textsIn('de') },
    translocoConfig: {
      availableLangs: ['en', 'de'],
      defaultLang: 'en',
      reRenderOnLangChange: true,
    },
    preloadLangs: true,
  });
}
