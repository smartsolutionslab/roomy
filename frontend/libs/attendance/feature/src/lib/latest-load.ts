import { Signal, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, Subject, catchError, switchMap } from 'rxjs';

export interface LatestLoad<Request, Result> {
  // The response to the last request; null before it arrives and after a failure.
  readonly value: Signal<Result | null>;
  readonly failure: Signal<unknown>;
  readonly loading: Signal<boolean>;
  // Cancel the running load, drop the value and load again; null only cancels and drops.
  load(request: Request | null): void;
  // Repeat the last request, keeping the value until the response replaces it.
  reload(): void;
}

// Runs one load at a time: starting the next one cancels the one before, so a slow response can never
// overwrite a newer one. A failure is reported and does not stop later loads.
export function latestLoad<Request, Result>(
  fetch: (request: Request) => Observable<Result>,
): LatestLoad<Request, Result> {
  const value = signal<Result | null>(null);
  const failure = signal<unknown>(null);
  const loading = signal(false);

  const requests = new Subject<Request | null>();
  let lastRequest: Request | null = null;

  requests
    .pipe(
      switchMap((request) =>
        request === null
          ? EMPTY
          : fetch(request).pipe(
              catchError((error: unknown) => {
                value.set(null);
                failure.set(error);
                loading.set(false);
                return EMPTY;
              }),
            ),
      ),
      takeUntilDestroyed(),
    )
    .subscribe((result) => {
      value.set(result);
      loading.set(false);
    });

  function send(request: Request | null): void {
    failure.set(null);
    loading.set(request !== null);
    // A load may start from an effect, which must not depend on signals read while fetching.
    untracked(() => requests.next(request));
  }

  function load(request: Request | null): void {
    lastRequest = request;
    value.set(null);
    send(request);
  }

  function reload(): void {
    if (lastRequest !== null) send(lastRequest);
  }

  return { value, failure, loading, load, reload };
}
