import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Translation, TranslocoLoader } from '@jsverse/transloco';
import { Observable, of } from 'rxjs';

import defaultTranslation from '../../../public/i18n/de.json';

import { defaultLanguage } from './available-languages';

@Injectable({ providedIn: 'root' })
export class TranslationLoader implements TranslocoLoader {
  private readonly http = inject(HttpClient);

  getTranslation(language: string): Observable<Translation> {
    if (language === defaultLanguage) return of(defaultTranslation);

    return this.http.get<Translation>(`/i18n/${language}.json`);
  }
}
