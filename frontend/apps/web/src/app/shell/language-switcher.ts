import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';

import { availableLanguages, LanguageCode } from '../i18n/available-languages';
import { LanguageService } from '../i18n/language.service';

@Component({
  selector: 'roomy-language-switcher',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective],
  templateUrl: './language-switcher.html',
  styleUrl: './language-switcher.css',
})
export class LanguageSwitcher {
  private readonly languageService = inject(LanguageService);

  protected readonly languages = availableLanguages;
  protected readonly activeLanguage = this.languageService.activeLanguage;

  protected selectLanguage(language: LanguageCode): void {
    this.languageService.choose(language);
  }
}
