import { TestBed } from '@angular/core/testing';
import { ThemeService } from '@roomy/shared-data-access';

import indexHtml from './index.html' with { loader: 'text' };

const themeColors = { light: '#ea580c', dark: '#16161b' };

function loadIndexHead() {
  const page = new DOMParser().parseFromString(indexHtml, 'text/html');
  const themeColor = page.querySelector('meta[name="theme-color"]') as HTMLMetaElement;
  document.head.append(document.importNode(themeColor));

  // Not as a <script> element: that would run in jsdom's own window, which the stubs do not reach.
  new Function(page.querySelector('head script')?.textContent ?? '')();
}

function operatingSystemPrefers(theme: 'light' | 'dark') {
  const matchMedia = () => ({ matches: theme === 'dark', addEventListener: () => undefined });
  vi.stubGlobal('matchMedia', matchMedia);
}

const shownTheme = () => document.documentElement.getAttribute('data-theme');
const shownThemeColor = () =>
  document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')?.content;

describe('Theme before the app starts', () => {
  beforeEach(() => localStorage.clear());

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    document.head
      .querySelectorAll('meta[name="theme-color"]')
      .forEach((element) => element.remove());
  });

  it.each([
    { stored: 'dark', system: 'light', expected: 'dark' },
    { stored: 'light', system: 'dark', expected: 'light' },
    { stored: null, system: 'dark', expected: 'dark' },
    { stored: null, system: 'light', expected: 'light' },
    { stored: 'purple', system: 'dark', expected: 'dark' },
  ] as const)(
    'is $expected for a stored "$stored" and a $system system, and the service agrees',
    ({ stored, system, expected }) => {
      if (stored) localStorage.setItem('roomy.theme', stored);
      operatingSystemPrefers(system);

      loadIndexHead();

      expect(shownTheme()).toBe(expected);
      expect(shownThemeColor()).toBe(themeColors[expected]);

      expect(TestBed.inject(ThemeService).theme()).toBe(expected);
      expect(shownTheme()).toBe(expected);
      expect(shownThemeColor()).toBe(themeColors[expected]);
    },
  );

  it('follows the operating system when the storage cannot be read', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('denied');
    });
    operatingSystemPrefers('dark');

    loadIndexHead();

    expect(shownTheme()).toBe('dark');
  });
});
