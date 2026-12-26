import { HttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef, Component, mergeApplicationConfig } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import axe from 'axe-core';

import enTranslations from '../../../public/i18n/en.json';
import { App } from '../app';
import { appConfig } from '../app.config';

const bannerText = /Ihre Sitzung wurde beendet/;

@Component({ template: '<label>Name <input /></label>' })
class FormPage {}

@Component({ template: '' })
class OtherPage {}

let application: ApplicationRef;
let http: HttpTestingController;
let router: Router;

function answerApiRequest(status: number): void {
  application.injector
    .get(HttpClient)
    .get('/offices')
    .subscribe({ error: () => undefined });
  http.expectOne('/offices').flush(null, { status, statusText: 'Failed' });
}

describe('Session ended banner', () => {
  beforeEach(async () => {
    localStorage.setItem('roomy.language', 'de');
    document.body.appendChild(document.createElement('roomy-root'));
    application = await bootstrapApplication(
      App,
      mergeApplicationConfig(appConfig, { providers: [provideHttpClientTesting()] }),
    );
    http = application.injector.get(HttpTestingController);
    http.expectOne('/bff/user').flush({ name: 'Ada Lovelace', roles: ['employee'] });
    router = application.injector.get(Router);
    router.resetConfig([
      { path: 'form', component: FormPage },
      { path: 'other', component: OtherPage },
    ]);
    await router.navigateByUrl('/form?day=1');
    await application.whenStable();
  });

  afterEach(() => {
    application.destroy();
    localStorage.clear();
  });

  it('appears once for several 401 answers and leaves the page, its text and the focus alone', async () => {
    const field = screen.getByRole<HTMLInputElement>('textbox', { name: 'Name' });
    await userEvent.type(field, 'Grace');
    const announcement = screen.getByRole('status');
    expect(announcement.textContent?.trim()).toBe('');

    answerApiRequest(401);
    answerApiRequest(401);
    await application.whenStable();

    expect(screen.getAllByText(bannerText)).toEqual([announcement]);
    expect(screen.getByRole('textbox', { name: 'Name' })).toBe(field);
    expect(field.value).toBe('Grace');
    expect(document.activeElement).toBe(field);
  });

  it('offers a sign-in that returns to the page the user is on', async () => {
    expect(screen.queryByRole('link', { name: 'Anmelden' })).toBeNull();

    answerApiRequest(401);

    const signIn = await screen.findByRole('link', { name: 'Anmelden' });
    expect(signIn.getAttribute('href')).toBe('/bff/login?returnUrl=%2Fform%3Fday%3D1');

    await router.navigateByUrl('/other');
    await application.whenStable();
    expect(signIn.getAttribute('href')).toBe('/bff/login?returnUrl=%2Fother');
  });

  it('does not appear after a 403', async () => {
    answerApiRequest(403);
    await application.whenStable();

    expect(screen.queryByText(bannerText)).toBeNull();
  });

  it('speaks English after a language switch', async () => {
    answerApiRequest(401);
    application.injector.get(TranslocoService).setActiveLang('en');
    for (const request of http.match('/i18n/en.json')) request.flush(enTranslations);

    expect(await screen.findByText(/Your session has ended/)).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Sign in' })).toBeTruthy();
  });

  it('has no detectable accessibility violations', async () => {
    answerApiRequest(401);
    await screen.findByText(bannerText);

    const results = await axe.run('roomy-root');

    expect(results.violations).toEqual([]);
  });
});
