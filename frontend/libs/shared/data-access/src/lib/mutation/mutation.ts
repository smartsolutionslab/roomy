import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, Signal, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';

import type { ResultMessage } from '../result-message';

export interface MutationOutcome<T> {
  // Updates the page and returns what to announce, or null when there is nothing to say.
  succeeded(value: T): ResultMessage | null;
  // Returns the Transloco key of the error, or null when the page shows the error itself, e.g. at a field.
  failed(error: HttpErrorResponse): string | null;
}

// The request state of an action that changes something: a page declares only the request and its outcome.
export interface Mutation {
  readonly pending: Signal<boolean>;
  readonly errorKey: Signal<string | null>;
  readonly result: Signal<ResultMessage | null>;
  // Clears the feedback and sends the request. A no-op while a request is pending.
  run<T>(request: () => Observable<T>, outcome: MutationOutcome<T>): void;
  // Clears the feedback; a pending request goes on.
  clear(): void;
}

export function mutation(): Mutation {
  const destroyRef = inject(DestroyRef);

  const pending = signal(false);
  const errorKey = signal<string | null>(null);
  const result = signal<ResultMessage | null>(null);

  function clear(): void {
    errorKey.set(null);
    result.set(null);
  }

  function run<T>(request: () => Observable<T>, outcome: MutationOutcome<T>): void {
    if (pending()) return;

    clear();
    pending.set(true);
    request()
      .pipe(takeUntilDestroyed(destroyRef))
      .subscribe({
        next: (value) => {
          pending.set(false);
          result.set(outcome.succeeded(value));
        },
        error: (error: HttpErrorResponse) => {
          pending.set(false);
          errorKey.set(outcome.failed(error));
        },
      });
  }

  return { pending, errorKey, result, run, clear };
}
