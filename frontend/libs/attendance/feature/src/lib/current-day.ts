import { DestroyRef, Signal, computed, inject, signal } from '@angular/core';
import { todayInBerlin } from '@roomy/attendance-api';

const CLOCK_CHECK_INTERVAL_MS = 60_000;

// The company's current day. It follows the clock, so a page left open past midnight does not stay on
// yesterday. A day set by the caller wins, which keeps the day rules deterministic under test.
export function currentDay(fixedDay: Signal<string | undefined>): Signal<string> {
  const clockDay = signal(todayInBerlin());
  const clockCheck = setInterval(() => clockDay.set(todayInBerlin()), CLOCK_CHECK_INTERVAL_MS);
  inject(DestroyRef).onDestroy(() => clearInterval(clockCheck));

  return computed(() => fixedDay() ?? clockDay());
}
