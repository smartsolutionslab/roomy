import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AttendanceGateway, MyReservation } from '@roomy/attendance-api';
import { cursorList } from '@roomy/shared-data-access';
import { Button, Message, Page } from '@roomy/shared-ui';

import { currentDay } from '../current-day';
import { reservationCancellation } from '../reservation-cancellation';
import { ReservationHistory } from '../reservation-history/reservation-history';
import { reservationSchedule } from '../reservation-schedule';

// The signed-in employee's own reservations: cancel is offered only on upcoming rows, and "change" is
// cancel + re-reserve (a navigation into the reserve flow), never a combined edit. `today` is an input
// defaulting to the Europe/Berlin calendar day, so the upcoming/past split is deterministic under test.
@Component({
  selector: 'roomy-my-reservations-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Page, Message, Button, ReservationHistory],
  templateUrl: './my-reservations-page.html',
})
export class MyReservationsPage {
  private readonly gateway = inject(AttendanceGateway);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly today = input<string>();
  private readonly currentDay = currentDay(this.today);

  // The endless reservation history: the helper owns the cursor accumulation; the upcoming/past split
  // derives from its accumulated items.
  protected readonly list = cursorList<MyReservation>((cursor) =>
    this.gateway.myReservations(cursor),
  );

  private readonly feedback = viewChild.required<ElementRef<HTMLElement>>('feedback');
  protected readonly cancellation = reservationCancellation(
    this.list,
    'attendance.mine',
    this.feedback,
  );

  private readonly schedule = reservationSchedule(this.list.items, this.currentDay);
  protected readonly upcoming = this.schedule.upcoming;
  protected readonly past = this.schedule.past;

  protected cancel(reservation: MyReservation): void {
    this.cancellation.cancel(reservation);
  }

  // Change = cancel + re-reserve: cancel the existing reservation, then go to the reserve flow to book
  // the new room/office/day. There is no single combined edit step; the row has warned about this.
  protected change(reservation: MyReservation): void {
    this.cancellation.cancel(reservation, () => {
      this.goToReserve();
      return null;
    });
  }

  protected goToReserve(): void {
    void this.router.navigate(['..', 'reserve'], { relativeTo: this.route });
  }
}
