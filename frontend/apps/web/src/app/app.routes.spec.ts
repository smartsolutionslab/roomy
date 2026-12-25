import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { SessionService } from '@roomy/shared-data-access';
import { NavigationService } from '@roomy/shared-feature';

import { appRoutes } from './app.routes';

function setupRouterForAdministrator(): Router {
  TestBed.configureTestingModule({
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
});
