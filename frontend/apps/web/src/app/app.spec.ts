import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes, withDisabledInitialNavigation } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { CurrentUser } from '@roomy/shared-data-access';
import { authGuard } from '@roomy/shared-feature';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import axe from 'axe-core';

import { App } from './app';
import { appRoutes } from './app.routes';
import { importTestTransloco } from './i18n/transloco-testing';

async function renderShell(session: CurrentUser | null = null) {
  const view = await render(App, {
    imports: [importTestTransloco()],
    providers: [
      provideZonelessChangeDetection(),
      // The real routes carry the nav metadata the sidebar is built from; initial navigation is
      // disabled so the shell test stays isolated from the feature pages' lazy loads.
      provideRouter(appRoutes, withDisabledInitialNavigation()),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });

  // The shell asks the BFF who is signed in on init (ADR-0030); answer that one request.
  const request = TestBed.inject(HttpTestingController).expectOne('/bff/user');
  if (session) {
    request.flush(session);
  } else {
    request.flush('Unauthorized', { status: 401, statusText: 'Unauthorized' });
  }
  await view.fixture.whenStable();

  return view;
}

const ada: CurrentUser = { name: 'Ada Lovelace', roles: ['employee', 'administrator'] };

let createdPages: number;

@Component({ template: '<h1>Test page</h1>' })
class TestPage {
  constructor() {
    createdPages += 1;
  }
}

async function renderUndecidedShell() {
  createdPages = 0;
  const routes: Routes = [
    { path: 'open', component: TestPage },
    { path: 'guarded', component: TestPage, canActivate: [authGuard] },
  ];
  await render(App, {
    imports: [importTestTransloco()],
    providers: [
      provideZonelessChangeDetection(),
      provideRouter(routes, withDisabledInitialNavigation()),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });
  const http = TestBed.inject(HttpTestingController);

  return {
    router: TestBed.inject(Router),
    answerWithUser: (user: CurrentUser) => http.expectOne('/bff/user').flush(user),
    answerWithStatus: (status: number) =>
      http.expectOne('/bff/user').flush(null, { status, statusText: 'Failed' }),
  };
}

function expectNoShellAndNoPage() {
  expect(screen.queryByRole('link', { name: 'Anmelden' })).toBeNull();
  expect(screen.queryByRole('navigation')).toBeNull();
  expect(screen.queryByRole('heading', { name: 'Test page' })).toBeNull();
}

describe('App shell before the session is decided', () => {
  it('shows only a loading screen while the session request is pending', async () => {
    const { router } = await renderUndecidedShell();
    await router.navigateByUrl('/open');

    expect(await screen.findByText('Anmeldung wird geprüft…')).toBeTruthy();
    expectNoShellAndNoPage();
  });

  it('creates the routed page exactly once when the session resolves', async () => {
    const { router, answerWithUser } = await renderUndecidedShell();
    await router.navigateByUrl('/open');
    expect(createdPages).toBe(0);

    answerWithUser(ada);

    expect(await screen.findByRole('heading', { name: 'Test page' })).toBeTruthy();
    expect(screen.getByRole('navigation', { name: 'Hauptnavigation' })).toBeTruthy();
    expect(createdPages).toBe(1);
  });

  it('offers a retry, and neither sign-in nor navigation, when the session check fails', async () => {
    const { router, answerWithStatus } = await renderUndecidedShell();
    void router.navigateByUrl('/guarded');

    answerWithStatus(500);

    expect((await screen.findByRole('alert')).textContent).toContain(
      'Ihre Anmeldung konnte nicht geprüft werden.',
    );
    expect(screen.getByRole('button', { name: 'Erneut versuchen' })).toBeTruthy();
    expectNoShellAndNoPage();
  });

  it('opens the requested page once a retry succeeds', async () => {
    const { router, answerWithStatus, answerWithUser } = await renderUndecidedShell();
    void router.navigateByUrl('/guarded');
    answerWithStatus(500);

    await userEvent.click(await screen.findByRole('button', { name: 'Erneut versuchen' }));
    answerWithUser(ada);

    expect(await screen.findByRole('heading', { name: 'Test page' })).toBeTruthy();
    expect(router.url).toBe('/guarded');
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('announces a second failure and keeps the focus on the retry button', async () => {
    const { answerWithStatus } = await renderUndecidedShell();
    answerWithStatus(500);

    const retry = await screen.findByRole('button', { name: 'Erneut versuchen' });
    await userEvent.click(retry);
    expect(await screen.findByText('Anmeldung wird geprüft…')).toBeTruthy();
    expect(screen.queryByRole('alert')).toBeNull();
    answerWithStatus(500);

    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(document.activeElement).toBe(retry);
  });

  it('has no detectable accessibility violations while the session check has failed', async () => {
    const { answerWithStatus } = await renderUndecidedShell();
    answerWithStatus(500);
    await screen.findByRole('alert');

    const results = await axe.run(document.body);

    expect(results.violations).toEqual([]);
  });
});

describe('App shell', () => {
  it('renders the branding and a skip link', async () => {
    await renderShell();

    // German is the default language (ADR-0045 / spec 012), so the shell renders in German.
    expect(screen.getByText('Räume buchen war noch nie so einfach.')).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Zum Hauptinhalt springen' })).toBeTruthy();
    expect(screen.getByRole('main')).toBeTruthy();
  });

  it.each([
    { view: 'public', session: null },
    { view: 'signed-in', session: ada },
  ])(
    'moves the focus to the main content of the $view page and stays on it',
    async ({ session }) => {
      await renderShell(session);
      const click = vi.fn((event: Event) => event.defaultPrevented);
      document.addEventListener('click', click, { once: true });

      await userEvent.click(screen.getByRole('link', { name: 'Zum Hauptinhalt springen' }));

      expect(document.activeElement).toBe(screen.getByRole('main'));
      expect(click).toHaveReturnedWith(true);
    },
  );

  it('has only the main navigation as a navigation landmark', async () => {
    await renderShell(ada);

    expect(screen.getAllByRole('navigation')).toEqual([
      screen.getByRole('navigation', { name: 'Hauptnavigation' }),
    ]);
  });

  it('switches the rendered language at runtime', async () => {
    const { fixture } = await renderShell();

    expect(screen.getByText('Räume buchen war noch nie so einfach.')).toBeTruthy();

    fixture.debugElement.injector.get(TranslocoService).setActiveLang('en');
    await fixture.whenStable();

    expect(screen.getByText('Booking rooms has never been this easy.')).toBeTruthy();
    expect(document.documentElement.lang).toBe('en');
  });

  it('offers a sign-in link when there is no session', async () => {
    await renderShell(null);

    // The public view offers sign-in both in the top bar and as the landing hero call to action.
    expect(screen.getAllByRole('link', { name: 'Anmelden' }).length).toBeGreaterThan(0);
  });

  it('shows the signed-in user and a sign-out control behind the account menu', async () => {
    await renderShell({ name: 'Ada Lovelace', roles: ['employee'] });

    // The account avatar opens a menu revealing the user's name and a sign-out action.
    await userEvent.click(screen.getByRole('button', { name: 'Kontomenü' }));

    expect(screen.getByText('Ada Lovelace')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Abmelden' })).toBeTruthy();
  });

  it('shows the self-service destinations to any signed-in employee', async () => {
    await renderShell({ name: 'Grace Hopper', roles: ['employee'] });

    expect(screen.getByRole('link', { name: 'Platz reservieren' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Meine Reservierungen' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Belegung' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Kalender' })).toBeTruthy();
  });

  it('offers the administration group and its sub-items to administrators', async () => {
    await renderShell({ name: 'Ada Lovelace', roles: ['employee', 'administrator'] });

    expect(screen.getByRole('button', { name: 'Verwaltung' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Im Namen' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Büros' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Konten' })).toBeTruthy();
  });

  it('collapses and expands the administration group of sub-items', async () => {
    await renderShell({ name: 'Ada Lovelace', roles: ['employee', 'administrator'] });

    const toggle = screen.getByRole('button', { name: 'Verwaltung' });
    const subnav = document.getElementById('admin-subnav');
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(subnav?.hasAttribute('inert')).toBe(false);
    expect(screen.getByRole('link', { name: 'Büros' })).toBeTruthy();

    await userEvent.click(toggle);

    // Collapsed: the disclosure reports it and the sub-items are inert (out of the tab order / a11y tree).
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(subnav?.hasAttribute('inert')).toBe(true);

    await userEvent.click(toggle);

    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(subnav?.hasAttribute('inert')).toBe(false);
    expect(screen.getByRole('link', { name: 'Büros' })).toBeTruthy();
  });

  it('does not offer the administrator-only links to a non-administrator', async () => {
    await renderShell({ name: 'Grace Hopper', roles: ['employee'] });

    expect(screen.queryByRole('button', { name: 'Verwaltung' })).toBeNull();
    expect(screen.queryByRole('link', { name: 'Konten' })).toBeNull();
    expect(screen.queryByRole('link', { name: 'Im Namen' })).toBeNull();
    expect(screen.queryByRole('link', { name: 'Büros' })).toBeNull();
  });

  it('has no detectable accessibility violations', async () => {
    const { container } = await renderShell();

    const results = await axe.run(container);

    expect(results.violations).toEqual([]);
  });
});
