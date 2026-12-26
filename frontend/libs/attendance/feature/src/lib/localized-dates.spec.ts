import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';

import { importAttendanceTestTransloco } from '../testing/transloco';

import { localizedDates } from './localized-dates';

function create() {
  TestBed.configureTestingModule({ imports: [importAttendanceTestTransloco()] });
  return TestBed.runInInjectionContext(() => localizedDates());
}

describe('localizedDates', () => {
  afterEach(() => vi.restoreAllMocks());

  it('formats a calendar day in the active language', () => {
    const dates = create();

    expect(dates().day('2026-06-10')).toBe('Wednesday, June 10, 2026');
    expect(dates().weekday('2026-06-10')).toBe('Wed');
    expect(dates().dayAndMonth('2026-06-10')).toBe('Jun 10');
    expect(dates().month('2026-06-01')).toBe('June 2026');
  });

  it('follows a switch of the language', () => {
    const dates = create();

    TestBed.inject(TranslocoService).setActiveLang('de');

    expect(dates().day('2026-06-10')).toBe('Mittwoch, 10. Juni 2026');
    expect(dates().weekday('2026-06-10')).toBe('Mi');
    expect(dates().dayAndMonth('2026-06-10')).toBe('10. Juni');
    expect(dates().month('2026-06-01')).toBe('Juni 2026');
  });

  it.each(['America/Los_Angeles', 'Pacific/Kiritimati'])(
    'keeps the calendar day in a browser in %s',
    (browserTimeZone) => {
      const NativeDateTimeFormat = Intl.DateTimeFormat;
      vi.spyOn(Intl, 'DateTimeFormat').mockImplementation(function (locales, options) {
        return new NativeDateTimeFormat(locales, { timeZone: browserTimeZone, ...options });
      });
      const dates = create();

      expect(dates().day('2026-06-01')).toBe('Monday, June 1, 2026');
      expect(dates().weekday('2026-06-01')).toBe('Mon');
      expect(dates().dayAndMonth('2026-06-01')).toBe('Jun 1');
      expect(dates().month('2026-06-01')).toBe('June 2026');
    },
  );
});
