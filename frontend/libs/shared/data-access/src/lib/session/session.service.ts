import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { ReplaySubject, catchError, firstValueFrom, of, throwError } from 'rxjs';

import { CurrentUser } from './current-user';

type SessionStatus = 'idle' | 'loading' | 'decided' | 'failed';

// Reads the current session from the BFF (`GET /bff/user`) over a relative, same-origin URL. Only a 401
// means no session and is surfaced as `null`; any other failure leaves the session undecided and can be
// retried with `load()`. The SPA never receives or handles a token.
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly httpClient = inject(HttpClient);
  private readonly currentUserState = signal<CurrentUser | null>(null);
  private readonly status = signal<SessionStatus>('idle');
  private readonly endedState = signal(false);
  private readonly decided$ = new ReplaySubject<void>(1);

  readonly currentUser = this.currentUserState.asReadonly();
  readonly loaded = computed(() => this.status() === 'decided');
  readonly failed = computed(() => this.status() === 'failed');
  readonly ended = this.endedState.asReadonly();
  readonly isAdministrator = computed(
    () => this.currentUserState()?.roles.includes('administrator') ?? false,
  );

  load(): void {
    if (this.status() === 'loading' || this.status() === 'decided') return;

    this.status.set('loading');
    this.httpClient
      .get<CurrentUser>('/bff/user')
      .pipe(
        catchError((error: HttpErrorResponse) =>
          error.status === 401 ? of(null) : throwError(() => error),
        ),
      )
      .subscribe({
        next: (user) => {
          this.currentUserState.set(user);
          this.status.set('decided');
          this.decided$.next();
        },
        error: () => this.status.set('failed'),
      });
  }

  // The user stays set: clearing it would replace the shell, and with it the page and its typed text.
  reportUnauthorized(): void {
    if (this.currentUserState()) this.endedState.set(true);
  }

  // Resolves only once the session is decided, so a route guard keeps its navigation pending through a
  // failed check and continues it after a successful retry.
  ensureLoaded(): Promise<void> {
    this.load();
    return firstValueFrom(this.decided$);
  }
}
