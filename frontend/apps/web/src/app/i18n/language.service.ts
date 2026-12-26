import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';

import { defaultLanguage, isLanguageCode, LanguageCode } from './available-languages';

@Injectable({ providedIn: 'root' })
export class LanguageService {
  private static readonly storageKey = 'roomy.language';

  private readonly window = inject(DOCUMENT).defaultView;
  private readonly transloco = inject(TranslocoService);

  readonly activeLanguage = this.transloco.activeLang;

  activateInitial(): void {
    this.transloco.setActiveLang(
      this.readStoredLanguage() ?? this.browserLanguage() ?? defaultLanguage,
    );
  }

  choose(language: LanguageCode): void {
    this.persist(language);
    this.transloco.setActiveLang(language);
  }

  private browserLanguage(): LanguageCode | undefined {
    return this.window?.navigator.languages
      .map((locale) => locale.split('-')[0])
      .find(isLanguageCode);
  }

  private readStoredLanguage(): LanguageCode | null {
    try {
      const stored = this.window?.localStorage.getItem(LanguageService.storageKey) ?? null;
      return isLanguageCode(stored) ? stored : null;
    } catch {
      return null;
    }
  }

  private persist(language: LanguageCode): void {
    try {
      this.window?.localStorage.setItem(LanguageService.storageKey, language);
    } catch {
      // Storage unavailable (private mode): the choice simply is not remembered across reloads.
    }
  }
}
