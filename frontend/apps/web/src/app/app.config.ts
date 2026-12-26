import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
  provideZonelessChangeDetection,
} from '@angular/core';
import {
  PreloadAllModules,
  provideRouter,
  TitleStrategy,
  withInMemoryScrolling,
  withPreloading,
} from '@angular/router';
import { sessionEndedInterceptor } from '@roomy/shared-data-access';

import { appRoutes } from './app.routes';
import { TranslatedTitleStrategy } from './i18n/translated-title.strategy';
import { provideAppTransloco } from './i18n/transloco.provider';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideZonelessChangeDetection(),
    provideRouter(
      appRoutes,
      withInMemoryScrolling({ scrollPositionRestoration: 'enabled', anchorScrolling: 'enabled' }),
      withPreloading(PreloadAllModules),
    ),
    provideHttpClient(withInterceptors([sessionEndedInterceptor])),
    provideAppTransloco(),
    { provide: TitleStrategy, useClass: TranslatedTitleStrategy },
  ],
};
