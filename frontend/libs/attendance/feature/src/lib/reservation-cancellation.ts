import { ElementRef, Signal, inject } from '@angular/core';
import { AttendanceGateway, MyReservation } from '@roomy/attendance-api';
import {
  type CursorList,
  type Mutation,
  type ResultMessage,
  errorKeyFor,
  mutation,
} from '@roomy/shared-data-access';

export interface ReservationCancellation extends Pick<
  Mutation,
  'pending' | 'errorKey' | 'result' | 'clear'
> {
  // `cancelled` returns what to announce; by default that the reservation is cancelled.
  cancel(reservation: MyReservation, cancelled?: () => ResultMessage | null): void;
}

// The cancel flow shared by the pages that list reservations: `namespace` selects the translation keys, and
// `feedback` is the focusable element around the page's messages.
export function reservationCancellation(
  list: CursorList<MyReservation>,
  namespace: string,
  feedback: Signal<ElementRef<HTMLElement>>,
): ReservationCancellation {
  const gateway = inject(AttendanceGateway);
  const cancellation = mutation();
  const errorKeys = { past_immutable: `${namespace}.errors.pastImmutable` };

  // The buttons the user pressed are gone or were disabled. When the row itself is gone, the page shows
  // something else by now and the user has moved on.
  function moveFocusFrom(reservation: MyReservation): void {
    const isListed = list.items()?.some((candidate) => candidate.id === reservation.id) ?? false;
    if (isListed) feedback().nativeElement.focus();
  }

  function cancel(
    reservation: MyReservation,
    cancelled: () => ResultMessage | null = () => ({ key: `${namespace}.cancelled` }),
  ): void {
    cancellation.run(() => gateway.cancel(reservation.id, reservation.date), {
      succeeded: () => {
        moveFocusFrom(reservation);
        list.update((items) => items.filter((candidate) => candidate.id !== reservation.id));
        return cancelled();
      },
      failed: (error) => {
        moveFocusFrom(reservation);
        return errorKeyFor(error, errorKeys, `${namespace}.errors.generic`);
      },
    });
  }

  const { pending, errorKey, result, clear } = cancellation;
  return { pending, errorKey, result, clear, cancel };
}
