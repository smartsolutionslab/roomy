import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef, Component, mergeApplicationConfig } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';

import deTranslations from '../../public/i18n/de.json';
import enTranslations from '../../public/i18n/en.json';

import { App } from './app';
import { appConfig } from './app.config';

@Component({ template: '' })
class TestPage {}

let application: ApplicationRef;

async function startApplication(): Promise<{ router: Router; http: HttpTestingController }> {
  document.body.appendChild(document.createElement('roomy-root'));
  application = await bootstrapApplication(
    App,
    mergeApplicationConfig(appConfig, { providers: [provideHttpClientTesting()] }),
  );
  const http = application.injector.get(HttpTestingController);
  http.expectOne('/bff/user').flush({ name: 'Ada Lovelace', roles: ['employee'] });

  return { router: application.injector.get(Router), http };
}

describe('Application configuration', () => {
  afterEach(() => application.destroy());

  it('titles the page in the active language and follows a language switch', async () => {
    const { router, http } = await startApplication();
    router.resetConfig([{ path: 'mine', title: 'attendance.mine.title', component: TestPage }]);

    await router.navigateByUrl('/mine');
    for (const request of http.match('/i18n/de.json')) request.flush(deTranslations);
    expect(document.title).toBe('Meine Reservierungen - Roomy');

    application.injector.get(TranslocoService).setActiveLang('en');
    for (const request of http.match('/i18n/en.json')) request.flush(enTranslations);
    expect(document.title).toBe('My reservations - Roomy');
  });
});
