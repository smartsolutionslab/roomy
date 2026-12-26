import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  Signal,
  afterNextRender,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { MyReservation } from '@roomy/attendance-api';
import { Button } from '@roomy/shared-ui';

import { localizedDates } from '../localized-dates';

type Action = 'cancel' | 'change';

let uniqueId = 0;

// One reservation of a list. Both actions give up the place, so the row asks before it emits the request.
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
  readonly pending = input(false);
  readonly cancelRequested = output();
  readonly changeRequested = output();

  private readonly dates = localizedDates();
  protected readonly date = computed(() => this.dates().day(this.reservation().date));

  protected readonly questionId = `roomy-reservation-question-${uniqueId++}`;
  protected readonly confirming = signal<Action | null>(null);

  private readonly injector = inject(Injector);
  private readonly question = viewChild<ElementRef<HTMLElement>>('question');
  private readonly cancelButton = viewChild<ElementRef<HTMLElement>>('cancelButton');
  private readonly changeButton = viewChild<ElementRef<HTMLElement>>('changeButton');

  protected ask(action: Action): void {
    this.confirming.set(action);
    this.focusOnceShown(this.question);
  }

  protected keep(action: Action): void {
    this.confirming.set(null);
    this.focusOnceShown(action === 'cancel' ? this.cancelButton : this.changeButton);
  }

  protected confirm(action: Action): void {
    if (action === 'cancel') this.cancelRequested.emit();
    else this.changeRequested.emit();
  }

  private focusOnceShown(element: Signal<ElementRef<HTMLElement> | undefined>): void {
    afterNextRender({ read: () => element()?.nativeElement.focus() }, { injector: this.injector });
  }
}
