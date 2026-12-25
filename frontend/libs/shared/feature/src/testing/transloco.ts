import { ModuleWithProviders } from '@angular/core';
import { TranslocoTestingModule } from '@jsverse/transloco';

// Test-only Transloco setup for this library's components. It carries just the keys the shared
// screens use, so the library's specs stay independent of the app's global translation files
// (importing those would cross the context:web boundary). Excluded from the library build.
const english = {
  shared: {
    notAuthorized: {
      title: 'Not authorized',
      message: 'You do not have permission to view this page.',
    },
    notFound: {
      title: 'Page not found',
      message: 'There is no page at this address.',
      home: 'Go to the start page',
    },
    theme: {
      toLight: 'Switch to light theme',
      toDark: 'Switch to dark theme',
    },
    account: {
      menu: 'Account menu',
      roleAdmin: 'Administrator',
      roleEmployee: 'Employee',
      signOut: 'Sign out',
    },
  },
};

const german = {
  shared: {
    notAuthorized: {
      title: 'Nicht berechtigt',
      message: 'Sie haben keine Berechtigung, diese Seite anzuzeigen.',
    },
    notFound: {
      title: 'Seite nicht gefunden',
      message: 'Unter dieser Adresse gibt es keine Seite.',
      home: 'Zur Startseite',
    },
    theme: {
      toLight: 'Zu hellem Design wechseln',
      toDark: 'Zu dunklem Design wechseln',
    },
    account: {
      menu: 'Kontomenü',
      roleAdmin: 'Administrator',
      roleEmployee: 'Mitarbeiter',
      signOut: 'Abmelden',
    },
  },
};

export function importSharedTestTransloco(): ModuleWithProviders<TranslocoTestingModule> {
  return TranslocoTestingModule.forRoot({
    langs: { en: english, de: german },
    translocoConfig: {
      availableLangs: ['en', 'de'],
      defaultLang: 'en',
      reRenderOnLangChange: true,
    },
    preloadLangs: true,
  });
}
