import { Signal, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslocoService } from '@jsverse/transloco';
import { asUtcDate } from '@roomy/attendance-api';

// Each function takes an ISO yyyy-MM-dd calendar day.
export interface LocalizedDates {
  day(date: string): string;
  weekday(date: string): string;
  dayAndMonth(date: string): string;
  month(date: string): string;
}

// The one place that turns calendar days into text, in the active language. The day is formatted in UTC,
// where asUtcDate puts it, so the time zone of the browser cannot shift it.
export function localizedDates(): Signal<LocalizedDates> {
  const transloco = inject(TranslocoService);
  const activeLanguage = toSignal(transloco.langChanges$, {
    initialValue: transloco.getActiveLang(),
  });

  return computed(() => {
    const language = activeLanguage();

    function formatter(options: Intl.DateTimeFormatOptions): (date: string) => string {
      const format = new Intl.DateTimeFormat(language, { ...options, timeZone: 'UTC' });
      return (date) => format.format(asUtcDate(date));
    }

    return {
      day: formatter({ dateStyle: 'full' }),
      weekday: formatter({ weekday: 'short' }),
      dayAndMonth: formatter({ day: 'numeric', month: 'short' }),
      month: formatter({ month: 'long', year: 'numeric' }),
    };
  });
}
