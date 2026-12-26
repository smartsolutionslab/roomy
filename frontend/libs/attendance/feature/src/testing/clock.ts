import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';

// Shortly before midnight in Berlin on 2026-06-08. Only the clock and the interval are faked, so
// user-event and the change detection keep running on real timers.
export function stopClockBeforeMidnight(): void {
  vi.useFakeTimers({ toFake: ['Date', 'setInterval', 'clearInterval'] });
  vi.setSystemTime(new Date('2026-06-08T21:59:30Z'));
}

export async function passMidnight(): Promise<void> {
  vi.advanceTimersByTime(60_000);
  await TestBed.inject(ApplicationRef).whenStable();
}
