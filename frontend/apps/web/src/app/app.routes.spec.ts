import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Route, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { TranslocoService } from '@jsverse/transloco';
import { SessionService } from '@roomy/shared-data-access';
import { NavigationService } from '@roomy/shared-feature';

import { appRoutes } from './app.routes';
import { availableLanguages } from './i18n/available-languages';
import { importTestTransloco } from './i18n/transloco-testing';

function setupRouterForAdministrator(): Router {
  TestBed.configureTestingModule({
    imports: [importTestTransloco()],
    providers: [
      provideZonelessChangeDetection(),
      provideRouter(appRoutes),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });
  TestBed.inject(SessionService).load();
  TestBed.inject(HttpTestingController)
    .expectOne('/bff/user')
    .flush({ name: 'Ada Lovelace', roles: ['employee', 'administrator'] });

  return TestBed.inject(Router);
}

function pagesOf(routes: readonly Route[]): Route[] {
  return routes.flatMap((route) => (route.loadComponent ? [route] : pagesOf(route.children ?? [])));
}

describe('App routes', () => {
  it('mounts every navigation entry under the path of its context', () => {
    setupRouterForAdministrator();

    const paths = TestBed.inject(NavigationService)
      .items()
      .map((item) => item.path);

    expect(paths).toEqual([
      '/attendance/reserve',
      '/attendance/mine',
      '/attendance/occupancy',
      '/attendance/calendar',
      '/attendance/on-behalf',
      '/organization/offices',
      '/organization/employees/directory',
      '/organization/employees/hire',
      '/identity/admin/users',
    ]);
  });

  it.each([
    ['/attendance', '/attendance/reserve'],
    ['/organization', '/organization/offices'],
    ['/identity', '/identity/account'],
  ])('redirects %s to %s', async (requested, opened) => {
    const router = setupRouterForAdministrator();

    await router.navigateByUrl(requested);

    expect(router.url).toBe(opened);
  });

  it.each(['/unknown', '/organization/unknown', '/unknown/deeper'])(
    'shows the localized not-found page for %s',
    async (url) => {
      setupRouterForAdministrator();

      const harness = await RouterTestingHarness.create(url);

      expect(harness.routeNativeElement?.querySelector('h1')?.textContent).toBe(
        'Seite nicht gefunden',
      );
    },
  );

  it.each(availableLanguages.map(({ code }) => code))(
    'gives every page a translated title of its own in %s',
    (language) => {
      setupRouterForAdministrator();
      const transloco = TestBed.inject(TranslocoService);
      const titleKeys = pagesOf(appRoutes).map((page) => String(page.title));

      const titles = titleKeys.map((titleKey) => transloco.translate(titleKey, {}, language));

      expect(titleKeys).toContain('attendance.mine.title');
      expect(titles.filter((title) => titleKeys.includes(title))).toEqual([]);
      expect(new Set(titles).size).toBe(titles.length);
    },
  );
});
