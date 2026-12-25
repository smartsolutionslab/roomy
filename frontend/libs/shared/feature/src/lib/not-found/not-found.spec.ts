import { provideZonelessChangeDetection } from '@angular/core';
import { provideRouter } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { render, screen } from '@testing-library/angular';

import { importSharedTestTransloco } from '../../testing/transloco';

import { NotFound } from './not-found';

describe('NotFound', () => {
  it('explains in the active language that the page does not exist and links to the start page', async () => {
    const { fixture } = await render(NotFound, {
      imports: [importSharedTestTransloco()],
      providers: [provideZonelessChangeDetection(), provideRouter([])],
    });

    expect(screen.getByRole('heading', { name: 'Page not found' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Go to the start page' }).getAttribute('href')).toBe(
      '/',
    );

    fixture.debugElement.injector.get(TranslocoService).setActiveLang('de');
    await fixture.whenStable();

    expect(screen.getByRole('heading', { name: 'Seite nicht gefunden' })).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Zur Startseite' })).toBeTruthy();
  });
});
