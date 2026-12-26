import { provideHttpClient } from '@angular/common/http';
import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import { provideRouter, TitleStrategy } from '@angular/router';

import { appRoutes } from './app.routes';
import { TranslatedTitleStrategy } from './i18n/translated-title.strategy';
import { provideAppTransloco } from './i18n/transloco.provider';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideRouter(appRoutes),
    provideHttpClient(),
    provideAppTransloco(),
    { provide: TitleStrategy, useClass: TranslatedTitleStrategy },
  ],
};
