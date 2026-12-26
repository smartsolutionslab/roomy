import { HttpErrorResponse } from '@angular/common/http';
import {
  EnvironmentInjector,
  createEnvironmentInjector,
  runInInjectionContext,
} from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject, of, throwError } from 'rxjs';

import { MutationOutcome, mutation } from './mutation';

const saved: MutationOutcome<string> = {
  succeeded: (name) => ({ key: 'page.saved', params: { name } }),
  failed: () => 'page.error',
};

const rejection = new HttpErrorResponse({ status: 500 });

function create() {
  return TestBed.runInInjectionContext(() => mutation());
}

describe('mutation', () => {
  it('starts without feedback and without a request', () => {
    const save = create();

    expect(save.pending()).toBe(false);
    expect(save.errorKey()).toBeNull();
    expect(save.result()).toBeNull();
  });

  it('is pending until the answer arrives, then exposes the result', () => {
    const answer = new Subject<string>();
    const save = create();

    save.run(() => answer, saved);
    expect(save.pending()).toBe(true);
    expect(save.result()).toBeNull();

    answer.next('Berlin');
    expect(save.pending()).toBe(false);
    expect(save.result()).toEqual({ key: 'page.saved', params: { name: 'Berlin' } });
  });

  it('sends no second request while one is pending', () => {
    const request = vi.fn(() => new Subject<string>());
    const save = create();

    save.run(request, saved);
    save.run(request, saved);

    expect(request).toHaveBeenCalledTimes(1);
  });

  it('exposes the error key and can run again after a failure', () => {
    const failed = vi.fn(() => 'page.error');
    const save = create();

    save.run(() => throwError(() => rejection), { ...saved, failed });
    expect(failed).toHaveBeenCalledWith(rejection);
    expect(save.pending()).toBe(false);
    expect(save.errorKey()).toBe('page.error');

    save.run(() => of('Berlin'), saved);
    expect(save.errorKey()).toBeNull();
    expect(save.result()?.key).toBe('page.saved');
  });

  it('removes the last feedback as soon as the next run starts', () => {
    const save = create();
    save.run(() => of('Berlin'), saved);

    save.run(() => new Subject<string>(), saved);

    expect(save.result()).toBeNull();
  });

  it('announces nothing when the outcome has no message', () => {
    const save = create();

    save.run(() => of('Berlin'), { ...saved, succeeded: () => null });

    expect(save.result()).toBeNull();
    expect(save.pending()).toBe(false);
  });

  it('clears the feedback but keeps a running request', () => {
    const answer = new Subject<string>();
    const save = create();
    save.run(() => throwError(() => rejection), saved);

    save.clear();
    expect(save.errorKey()).toBeNull();

    save.run(() => answer, saved);
    save.clear();
    expect(save.pending()).toBe(true);
    expect(answer.observed).toBe(true);
  });

  it('ends the request with the page', () => {
    const answer = new Subject<string>();
    const injector = createEnvironmentInjector([], TestBed.inject(EnvironmentInjector));
    const save = runInInjectionContext(injector, () => mutation());
    save.run(() => answer, saved);

    injector.destroy();

    expect(answer.observed).toBe(false);
  });
});
