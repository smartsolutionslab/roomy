import { Injector, runInInjectionContext, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';

import { currentDay } from './current-day';

describe('currentDay', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date('2026-06-08T21:59:30Z'));
  });
  afterEach(() => vi.useRealTimers());

  it('follows the day in Berlin within a minute after midnight', () => {
    const day = TestBed.runInInjectionContext(() => currentDay(signal(undefined)));
    expect(day()).toBe('2026-06-08');

    vi.advanceTimersByTime(60_000);

    expect(day()).toBe('2026-06-09');
  });

  it('stays on a day set by the caller', () => {
    const day = TestBed.runInInjectionContext(() => currentDay(signal('2026-01-02')));

    vi.advanceTimersByTime(60_000);

    expect(day()).toBe('2026-01-02');
  });

  it('stops looking at the clock when its owner is destroyed', () => {
    runInInjectionContext(TestBed.inject(Injector), () => currentDay(signal(undefined)));
    expect(vi.getTimerCount()).toBe(1);

    TestBed.resetTestingModule();

    expect(vi.getTimerCount()).toBe(0);
  });
});
