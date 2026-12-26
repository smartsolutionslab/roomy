import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { provideRouter, Router, TitleStrategy } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import enTranslations from '../../../public/i18n/en.json';
import { LanguageSwitcher } from '../shell/language-switcher';

import { TranslatedTitleStrategy } from './translated-title.strategy';
import { provideAppTransloco } from './transloco.provider';

const transfersPerLoad = 3;

@Component({
  imports: [TranslocoDirective, LanguageSwitcher],
  template: `
    <ng-container *transloco="let translate">
      <h1>{{ translate('shell.skipToContent') }}</h1>
    </ng-container>
    <roomy-language-switcher />
  `,
})
class TestPage {}

async function startApp() {
  await render(TestPage, {
    providers: [
      provideZonelessChangeDetection(),
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([{ path: '', title: 'shell.reserveLink', component: TestPage }]),
      provideAppTransloco(),
      { provide: TitleStrategy, useClass: TranslatedTitleStrategy },
    ],
  });
  await TestBed.inject(Router).navigateByUrl('/');

  return {
    http: TestBed.inject(HttpTestingController),
    transloco: TestBed.inject(TranslocoService),
    title: TestBed.inject(Title),
  };
}

function failEnglish(http: HttpTestingController) {
  for (let transfer = 0; transfer < transfersPerLoad; transfer += 1) {
    http.expectOne('/i18n/en.json').flush(null, { status: 503, statusText: 'Unavailable' });
  }
}

function browserAsksFor(...languages: string[]) {
  vi.spyOn(window.navigator, 'languages', 'get').mockReturnValue(languages);
}

describe('App language', () => {
  beforeEach(() => {
    localStorage.clear();
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
  });

  it.each([
    { browser: ['en-GB', 'de'], expected: 'en' },
    { browser: ['fr-FR', 'en-US', 'de'], expected: 'en' },
    { browser: ['de-AT', 'en'], expected: 'de' },
    { browser: ['fr'], expected: 'de' },
    { browser: [], expected: 'de' },
  ])('starts in $expected for a browser that asks for $browser', async ({ browser, expected }) => {
    browserAsksFor(...browser);

    const { transloco } = await startApp();

    expect(transloco.getActiveLang()).toBe(expected);
  });

  it('starts in the stored language, whatever the browser asks for', async () => {
    browserAsksFor('en');
    localStorage.setItem('roomy.language', 'de');

    const { transloco } = await startApp();

    expect(transloco.getActiveLang()).toBe('de');
  });

  it('ignores a stored language that Roomy does not support', async () => {
    browserAsksFor('en');
    localStorage.setItem('roomy.language', 'fr');

    const { transloco } = await startApp();

    expect(transloco.getActiveLang()).toBe('en');
  });

  it('starts and switches without a usable storage', async () => {
    browserAsksFor('en');
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('denied');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('denied');
    });
    const { http, transloco } = await startApp();
    http.expectOne('/i18n/en.json').flush(enTranslations);

    await userEvent.click(await screen.findByRole('button', { name: 'German' }));

    expect(transloco.getActiveLang()).toBe('de');
  });

  it('stores the language the user chooses', async () => {
    browserAsksFor('de');
    const { http } = await startApp();
    expect(localStorage.getItem('roomy.language')).toBeNull();

    await userEvent.click(await screen.findByRole('button', { name: 'Englisch' }));
    http.expectOne('/i18n/en.json').flush(enTranslations);

    expect(await screen.findByRole('heading', { name: 'Skip to main content' })).toBeTruthy();
    expect(localStorage.getItem('roomy.language')).toBe('en');
  });

  it('shows German texts and a German title when the English texts cannot be loaded', async () => {
    browserAsksFor('en');
    const { http, title } = await startApp();

    failEnglish(http);

    expect(await screen.findByRole('heading', { name: 'Zum Hauptinhalt springen' })).toBeTruthy();
    expect(title.getTitle()).toBe('Platz reservieren - Roomy');
    expect(localStorage.getItem('roomy.language')).toBeNull();
  });

  it('stays in German when switching to English fails, and tries again on request', async () => {
    browserAsksFor('de');
    const { http, title } = await startApp();
    await userEvent.click(await screen.findByRole('button', { name: 'Englisch' }));

    failEnglish(http);

    expect(await screen.findByRole('button', { name: 'Deutsch', pressed: true })).toBeTruthy();
    expect(screen.getByRole('heading', { name: 'Zum Hauptinhalt springen' })).toBeTruthy();
    expect(title.getTitle()).toBe('Platz reservieren - Roomy');

    await userEvent.click(screen.getByRole('button', { name: 'Englisch' }));
    http.expectOne('/i18n/en.json').flush(enTranslations);

    expect(await screen.findByRole('heading', { name: 'Skip to main content' })).toBeTruthy();
    expect(title.getTitle()).toBe('Reserve a place - Roomy');
  });

  it('shows the German text for a key that is missing in English', async () => {
    browserAsksFor('en');
    const { http } = await startApp();
    const { skipToContent, ...shell } = enTranslations.shell;

    http.expectOne('/i18n/en.json').flush({ ...enTranslations, shell });

    expect(skipToContent).toBeTruthy();
    expect(await screen.findByRole('heading', { name: 'Zum Hauptinhalt springen' })).toBeTruthy();
    expect(screen.getByRole('button', { name: 'German' })).toBeTruthy();
  });
});
