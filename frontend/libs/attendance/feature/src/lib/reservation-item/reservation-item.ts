import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { MyReservation } from '@roomy/attendance-api';
import { Button } from '@roomy/shared-ui';

import { localizedDates } from '../localized-dates';

@Component({
  selector: 'roomy-reservation-item',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Button],
  templateUrl: './reservation-item.html',
  styleUrl: './reservation-item.css',
})
export class ReservationItem {
  readonly reservation = input.required<MyReservation>();
  readonly namespace = input.required<string>();
  readonly showActions = input(false);
  readonly showChange = input(false);
  readonly cancelRequested = output();
  readonly changeRequested = output();

  private readonly dates = localizedDates();
  protected readonly date = computed(() => this.dates().day(this.reservation().date));
}
