import { inject, Injectable } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { TranslocoService } from '@jsverse/transloco';
import { combineLatest, map, ReplaySubject, switchMap } from 'rxjs';

// Reads a route's `title` as a Transloco key. `selectTranslate` waits for the translations and emits again
// on a language switch, so the title follows the language without a navigation.
@Injectable()
export class TranslatedTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly transloco = inject(TranslocoService);
  private readonly titleKey$ = new ReplaySubject<string | undefined>(1);

  constructor() {
    super();

    this.titleKey$
      .pipe(
        switchMap((titleKey) => this.translate(titleKey)),
        takeUntilDestroyed(),
      )
      .subscribe((title) => this.title.setTitle(title));
  }

  override updateTitle(snapshot: RouterStateSnapshot): void {
    this.titleKey$.next(this.buildTitle(snapshot));
  }

  private translate(titleKey: string | undefined) {
    const appName$ = this.transloco.selectTranslate<string>('shell.appName');
    if (!titleKey) return appName$;

    return combineLatest([this.transloco.selectTranslate<string>(titleKey), appName$]).pipe(
      map(([page, appName]) => `${page} - ${appName}`),
    );
  }
}
