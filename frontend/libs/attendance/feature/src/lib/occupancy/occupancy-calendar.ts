import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import {
  AttendanceGateway,
  OccupancyScope,
  addMonths,
  isSameMonth,
  monthGrid,
  rangeFor,
} from '@roomy/attendance-api';
import { Button, Heat, Message, UsageBar } from '@roomy/shared-ui';
import { EMPTY, expand, map, reduce } from 'rxjs';

import { bookableOfficesCatalogue } from '../bookable-offices-catalogue';
import { currentDay } from '../current-day';
import { latestLoad } from '../latest-load';
import { localizedDates } from '../localized-dates';

import { occupancyLoad } from './occupancy-load';
import { OccupancyShell } from './occupancy-shell';

interface CalendarCell {
  readonly date: string;
  readonly dayNumber: number;
  readonly inMonth: boolean;
  readonly mine: boolean;
  // Null outside the month and until the occupancy is known; the cell then stays untinted.
  readonly figure: { readonly occupied: number; readonly capacity: number } | null;
  readonly fullness: number | null;
}

// The occupancy calendar: a month grid where each in-month day shows its occupancy figure (the office
// rollup for the chosen scope) and the days the viewer holds a reservation are highlighted with a
// non-colour cue. Figures come from one month-range `occupancy` call; the highlight from
// `myReservations`, which depends on neither the scope nor the month and is read only once.
@Component({
  selector: 'roomy-occupancy-calendar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Button, Message, OccupancyShell, Heat, UsageBar],
  templateUrl: './occupancy-calendar.html',
  styleUrl: './occupancy-calendar.css',
})
export class OccupancyCalendar {
  private readonly gateway = inject(AttendanceGateway);

  readonly today = input<string>();
  private readonly currentDay = currentDay(this.today);

  protected readonly catalogue = bookableOfficesCatalogue();
  protected readonly scope = signal<OccupancyScope | null>(null);
  private readonly anchorMonth = signal<string | null>(null);
  private readonly month = computed(
    () => this.anchorMonth() ?? rangeFor('month', this.currentDay()).from,
  );

  private readonly range = computed(() => rangeFor('month', this.month()));
  private readonly occupancy = occupancyLoad(this.scope, this.range, this.catalogue);

  // The history is keyset-paginated and date-ordered, so the displayed month may be on any page: walk
  // them all.
  private readonly myDays = latestLoad<void, ReadonlySet<string>>(() =>
    this.gateway.myReservations().pipe(
      expand((page) => (page.nextCursor ? this.gateway.myReservations(page.nextCursor) : EMPTY)),
      reduce((dates, page) => [...dates, ...page.items.map((item) => item.date)], [] as string[]),
      map((dates) => new Set(dates)),
    ),
  );

  protected readonly loading = computed(() => this.occupancy.loading() || this.myDays.loading());
  protected readonly errorKey = computed(() => {
    if (this.scope() === null) return null;

    const reservationsFailed = this.myDays.failure() !== null;
    return this.occupancy.errorKey() ?? (reservationsFailed ? 'attendance.mine.loadError' : null);
  });
  protected readonly canRetry = computed(
    () => this.errorKey() !== null && !this.occupancy.scopeUnknown(),
  );

  private readonly dates = localizedDates();
  protected readonly monthLabel = computed(() => this.dates().month(this.month()));
  protected readonly weeks = computed<CalendarCell[][]>(() => {
    const month = this.month();
    const myDays = this.myDays.value();
    const offices = new Map(this.occupancy.days()?.map((day) => [day.date, day.office]));

    return monthGrid(month).map((week) =>
      week.map((date) => {
        const figure = offices.get(date) ?? null;
        return {
          date,
          dayNumber: Number(date.slice(8)),
          inMonth: isSameMonth(date, month),
          mine: myDays?.has(date) ?? false,
          figure,
          fullness: figure && (figure.capacity > 0 ? figure.occupied / figure.capacity : 0),
        };
      }),
    );
  });
  protected readonly weekdayLabels = computed(() =>
    this.weeks()[0].map((cell) => this.dates().weekday(cell.date)),
  );

  private readonly monthHeading = viewChild<ElementRef<HTMLElement>>('monthHeading');

  constructor() {
    this.myDays.load();
  }

  protected previousMonth(): void {
    this.anchorMonth.set(addMonths(this.month(), -1));
  }

  protected nextMonth(): void {
    this.anchorMonth.set(addMonths(this.month(), 1));
  }

  // The retry button disappears with the error, so focus moves to the month it was about.
  protected retry(): void {
    if (this.occupancy.errorKey() !== null) this.occupancy.reload();
    if (this.myDays.failure() !== null) this.myDays.reload();
    this.monthHeading()?.nativeElement.focus();
  }
}
