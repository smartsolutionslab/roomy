import { DOCUMENT } from '@angular/common';
import { computed, Injectable, inject, signal } from '@angular/core';

export type ThemePreference = 'light' | 'dark';

// Owns the light/dark colour theme. The resolved preference is reflected onto a `data-theme` attribute
// on <html>, which the global token sheet keys off (styles.css). With no stored choice it follows the OS
// `prefers-color-scheme`, also when that changes; an explicit toggle is persisted to localStorage and wins
// from then on. The inline script in the app's index.html resolves the theme the same way before the first
// paint. Access to `localStorage`/`matchMedia` goes through the injected document and is guarded so the
// service is safe under zoneless/SSR where those globals may be absent.
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private static readonly storageKey = 'roomy.theme';

  private readonly document = inject(DOCUMENT);
  private readonly darkSystem = this.document.defaultView?.matchMedia?.(
    '(prefers-color-scheme: dark)',
  );
  private readonly systemTheme = signal(this.readSystemTheme());
  private readonly chosenTheme = signal(this.readStoredTheme());

  readonly theme = computed(() => this.chosenTheme() ?? this.systemTheme());

  constructor() {
    this.apply();
    this.darkSystem?.addEventListener('change', () => {
      this.systemTheme.set(this.readSystemTheme());
      this.apply();
    });
  }

  toggle(): void {
    this.set(this.theme() === 'dark' ? 'light' : 'dark');
  }

  set(theme: ThemePreference): void {
    this.chosenTheme.set(theme);
    this.persist(theme);
    this.apply();
  }

  private readSystemTheme(): ThemePreference {
    return this.darkSystem?.matches ? 'dark' : 'light';
  }

  private apply(): void {
    const theme = this.theme();
    this.document.documentElement.setAttribute('data-theme', theme);

    const themeColor = this.document.querySelector<HTMLMetaElement>('meta[name="theme-color"]');
    const color = themeColor?.dataset[theme];
    if (themeColor && color) themeColor.content = color;
  }

  private readStoredTheme(): ThemePreference | null {
    try {
      const stored = this.document.defaultView?.localStorage?.getItem(ThemeService.storageKey);
      return stored === 'light' || stored === 'dark' ? stored : null;
    } catch {
      return null;
    }
  }

  private persist(theme: ThemePreference): void {
    try {
      this.document.defaultView?.localStorage?.setItem(ThemeService.storageKey, theme);
    } catch {
      // Storage unavailable (private mode / SSR): the choice simply is not remembered across reloads.
    }
  }
}
