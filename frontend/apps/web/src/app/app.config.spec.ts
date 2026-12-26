import { ViewportScroller } from '@angular/common';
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

  it('starts a new page at the top and restores the position on the way back', async () => {
    const { router } = await startApplication();
    const scroller = application.injector.get(ViewportScroller);
    const scrollToPosition = vi.spyOn(scroller, 'scrollToPosition').mockReturnValue();
    const position = vi.spyOn(scroller, 'getScrollPosition');
    router.resetConfig([
      { path: 'list', component: TestPage },
      { path: 'other', component: TestPage },
    ]);
    await router.navigateByUrl('/list');

    position.mockReturnValue([0, 640]);
    await router.navigateByUrl('/other');
    await vi.waitFor(() => expect(scrollToPosition.mock.lastCall?.[0]).toEqual([0, 0]));

    window.history.back();
    await vi.waitFor(() => expect(scrollToPosition.mock.lastCall?.[0]).toEqual([0, 640]));
    expect(router.url).toBe('/list');
  });

  it('loads the lazy pages in the background after the first navigation', async () => {
    const { router } = await startApplication();
    const loadLazyPage = vi.fn(() => Promise.resolve(TestPage));
    router.resetConfig([
      { path: 'first', component: TestPage },
      { path: 'lazy', loadComponent: loadLazyPage },
    ]);

    await router.navigateByUrl('/first');

    await vi.waitFor(() => expect(loadLazyPage).toHaveBeenCalledOnce());
  });
});
