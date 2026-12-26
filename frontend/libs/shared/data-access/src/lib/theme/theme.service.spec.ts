import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';

import { ThemeService } from './theme.service';

describe('ThemeService', () => {
  let documentRef: Document;

  function inject(): ThemeService {
    const service = TestBed.inject(ThemeService);
    documentRef = TestBed.inject(DOCUMENT);
    return service;
  }

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
  });

  afterEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
  });

  it('defaults to light and reflects it onto the document when nothing is stored', () => {
    const theme = inject();

    expect(theme.theme()).toBe('light');
    expect(documentRef.documentElement.getAttribute('data-theme')).toBe('light');
  });

  it('toggles to dark, updates the document attribute, and persists the choice', () => {
    const theme = inject();

    theme.toggle();

    expect(theme.theme()).toBe('dark');
    expect(documentRef.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(localStorage.getItem('roomy.theme')).toBe('dark');
  });

  it('restores a previously stored preference on initialization', () => {
    localStorage.setItem('roomy.theme', 'dark');

    const theme = inject();

    expect(theme.theme()).toBe('dark');
    expect(documentRef.documentElement.getAttribute('data-theme')).toBe('dark');
  });

  describe('with an operating system theme', () => {
    let systemPrefersDark: boolean;
    let systemListeners: ((event: { matches: boolean }) => void)[];

    function changeSystemTheme(theme: 'light' | 'dark') {
      systemPrefersDark = theme === 'dark';
      systemListeners.forEach((listener) => listener({ matches: systemPrefersDark }));
    }

    beforeEach(() => {
      systemPrefersDark = false;
      systemListeners = [];
      vi.stubGlobal('matchMedia', () => ({
        get matches() {
          return systemPrefersDark;
        },
        addEventListener: (_type: string, listener: (event: { matches: boolean }) => void) =>
          systemListeners.push(listener),
      }));

      const themeColor = document.createElement('meta');
      themeColor.name = 'theme-color';
      themeColor.dataset['light'] = '#ffffff';
      themeColor.dataset['dark'] = '#000000';
      document.head.append(themeColor);
    });

    afterEach(() => {
      vi.unstubAllGlobals();
      document.querySelector('meta[name="theme-color"]')?.remove();
    });

    const shownThemeColor = () =>
      document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')?.content;

    it('follows a change while the user has not chosen a theme', () => {
      const theme = inject();
      expect(theme.theme()).toBe('light');
      expect(shownThemeColor()).toBe('#ffffff');

      changeSystemTheme('dark');

      expect(theme.theme()).toBe('dark');
      expect(documentRef.documentElement.getAttribute('data-theme')).toBe('dark');
      expect(shownThemeColor()).toBe('#000000');
      expect(localStorage.getItem('roomy.theme')).toBeNull();
    });

    it('keeps the stored theme when the operating system changes', () => {
      localStorage.setItem('roomy.theme', 'light');
      const theme = inject();

      changeSystemTheme('dark');

      expect(theme.theme()).toBe('light');
      expect(documentRef.documentElement.getAttribute('data-theme')).toBe('light');
    });

    it('keeps a choice that could not be stored when the operating system changes', () => {
      const theme = inject();
      const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
        throw new Error('denied');
      });
      theme.toggle();
      theme.toggle();
      setItem.mockRestore();

      changeSystemTheme('dark');

      expect(theme.theme()).toBe('light');
    });

    it('gives the page the colour of the chosen theme', () => {
      const theme = inject();

      theme.toggle();

      expect(shownThemeColor()).toBe('#000000');
    });
  });
});
