import { provideZonelessChangeDetection } from '@angular/core';
import { provideRouter, Router } from '@angular/router';
import { render, screen } from '@testing-library/angular';

import { importTestTransloco } from '../i18n/transloco-testing';

import { Topbar } from './topbar';

describe('Topbar', () => {
  it('renders a banner with the brand and a sign-in call to action', async () => {
    const { container } = await render(Topbar, {
      imports: [importTestTransloco()],
      providers: [provideZonelessChangeDetection(), provideRouter([])],
    });

    expect(screen.getByRole('banner')).toBeTruthy();
    expect(container.querySelector('a[href="/bff/login?returnUrl=%2F"]')).toBeTruthy();
  });

  it('returns to the current page after signing in', async () => {
    const { fixture } = await render(Topbar, {
      imports: [importTestTransloco()],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([{ path: 'unknown', children: [] }]),
      ],
    });

    await fixture.debugElement.injector.get(Router).navigateByUrl('/unknown?from=mail');
    await fixture.whenStable();

    expect(screen.getByRole('link', { name: 'Anmelden' }).getAttribute('href')).toBe(
      '/bff/login?returnUrl=%2Funknown%3Ffrom%3Dmail',
    );
  });
});
