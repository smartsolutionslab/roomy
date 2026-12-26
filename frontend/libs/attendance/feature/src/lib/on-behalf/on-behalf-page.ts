import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslocoDirective } from '@jsverse/transloco';
import { AttendanceGateway, Employee, MyReservation } from '@roomy/attendance-api';
import { cursorList } from '@roomy/shared-data-access';
import { Button, Combobox, Message, Page, type SelectOption } from '@roomy/shared-ui';
import { EMPTY, Subject, debounceTime, distinctUntilChanged, filter, map } from 'rxjs';

import { currentDay } from '../current-day';
import { reservationCancellation } from '../reservation-cancellation';
import { ReservationHistory } from '../reservation-history/reservation-history';
import { reservationSchedule } from '../reservation-schedule';
import { ReservePage } from '../reserve/reserve-page';

// The administrator on-behalf page: pick an employee, then reserve for them (the embedded reserve flow
// with `onBehalfOf` set) and view/cancel their reservations. Admin-gated by the route; the server also
// enforces admin on the directory/by-employee reads and on-behalf reserve. `today` is an input
// defaulting to the Europe/Berlin day so the upcoming/past split is deterministic.
@Component({
  selector: 'roomy-on-behalf-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, ReservePage, ReservationHistory, Page, Message, Combobox, Button],
  templateUrl: './on-behalf-page.html',
})
export class OnBehalfPage {
  private readonly gateway = inject(AttendanceGateway);
  private readonly destroyRef = inject(DestroyRef);

  readonly today = input<string>();
  protected readonly currentDay = currentDay(this.today);

  // The debounced name search over the on-behalf directory. Blank means "no filter"; null, sent by a pick,
  // replaces a search that is still waiting.
  private readonly searchInput = new Subject<string | null>();
  protected readonly query = signal('');

  // The endless employee directory feeding the picker. The fetch reads the current search query, so
  // reload() re-runs it ranked by name similarity whenever the query changes.
  protected readonly employeesList = cursorList<Employee>((cursor) =>
    this.gateway.listEmployees(this.query(), cursor),
  );

  private readonly searchField = viewChild(Combobox, { read: ElementRef<HTMLElement> });

  // The picked employee itself, not a lookup in the directory: a search answered after the pick may no
  // longer contain them.
  protected readonly selectedEmployee = signal<Employee | null>(null);

  protected readonly employeeOptions = computed<SelectOption[]>(() =>
    (this.employeesList.items() ?? []).map((employee) => ({
      value: employee.id,
      label: employee.name,
    })),
  );

  protected readonly listedKey = computed(() =>
    this.employeesList.hasMore()
      ? 'attendance.onBehalf.listedWithMore'
      : 'attendance.onBehalf.listed',
  );

  // The chosen employee's reservations: deferred until a pick, then reloaded from the first page
  // whenever the selection changes (chooseEmployee) or a booking is made (onReserved). The fetch reads
  // the current selection, so reset() re-runs it for the newly picked employee.
  protected readonly reservationsList = cursorList<MyReservation>(
    (cursor) => {
      // Only ever driven (reset/loadMore) while an employee is selected — chooseEmployee clears the list
      // instead of loading when the selection is empty — so the null branch is unreachable.
      const employee = this.selectedEmployee();
      return employee === null ? EMPTY : this.gateway.reservationsFor(employee.id, cursor);
    },
    { autoLoad: false },
  );

  private readonly feedback = viewChild.required<ElementRef<HTMLElement>>('feedback');
  protected readonly cancellation = reservationCancellation(
    this.reservationsList,
    'attendance.onBehalf',
    this.feedback,
  );

  private readonly schedule = reservationSchedule(this.reservationsList.items, this.currentDay);
  protected readonly upcoming = this.schedule.upcoming;
  protected readonly past = this.schedule.past;

  constructor() {
    this.searchInput
      .pipe(
        debounceTime(250),
        filter((value) => value !== null),
        map((value) => value.trim()),
        distinctUntilChanged(),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((query) => this.applySearch(query));
  }

  protected onSearch(query: string): void {
    this.searchInput.next(query);
  }

  // A new query reloads the directory from the first page (ranked by similarity) and drops any pick the
  // narrowed results may no longer contain, so the page never shows a reserve flow for a hidden employee.
  private applySearch(query: string): void {
    this.query.set(query);
    this.selectedEmployee.set(null);
    this.reservationsList.clear();
    this.cancellation.clear();
    this.employeesList.reload();
  }

  // The retry button disappears with the error, so focus moves back to the search field.
  protected retrySearch(): void {
    this.employeesList.loadMore();
    this.searchField()?.nativeElement.querySelector('input')?.focus();
  }

  protected chooseEmployee(employeeValue: string): void {
    this.searchInput.next(null);
    this.selectedEmployee.set(
      this.employeesList.items()?.find((employee) => employee.id === employeeValue) ?? null,
    );
    this.cancellation.clear();
    if (this.selectedEmployee() === null) {
      this.reservationsList.clear();
    } else {
      this.reservationsList.reset();
    }
  }

  // The embedded reserve flow announces its own success; reload the employee's reservations from the
  // first page so the new booking appears.
  protected onReserved(): void {
    this.reservationsList.reset();
  }

  protected cancel(reservation: MyReservation): void {
    this.cancellation.cancel(reservation);
  }
}
