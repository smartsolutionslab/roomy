import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import {
  AttendanceGateway,
  MyReservation,
  ReservationId,
  officeId,
  reservationId,
  roomId,
} from '@roomy/attendance-api';
import type { Page } from '@roomy/shared-data-access';
import { render, screen } from '@testing-library/angular';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { passMidnight, stopClockBeforeMidnight } from '../../testing/clock';
import { importAttendanceTestTransloco } from '../../testing/transloco';

import { MyReservationsPage } from './my-reservations-page';

function reservation(id: string, date: string, roomName: string): MyReservation {
  return {
    id: reservationId(id),
    officeId: officeId('o1'),
    officeName: 'Munich',
    roomId: roomId('r1'),
    roomName,
    date,
  };
}

const upcoming = reservation('res-up', '2026-06-10', 'A1');
const past = reservation('res-past', '2026-06-05', 'B1');

function page(items: MyReservation[], nextCursor: string | null = null): Page<MyReservation> {
  return { items, nextCursor };
}

interface Stub {
  today?: string | undefined;
  list?: (cursor?: string) => Observable<Page<MyReservation>>;
  cancel?: (reservation: ReservationId, date: string) => Observable<void>;
}

function renderPage(reservations: MyReservation[], stub: Stub = {}) {
  const navigated: { commands: unknown[] }[] = [];
  const gateway = {
    listBookableOffices: () => of([]),
    occupancyForOffice: () => of([]),
    reserve: () => of(reservationId('res1')),
    myReservations: stub.list ?? (() => of(page(reservations))),
    cancel: stub.cancel ?? (() => of(undefined)),
  };
  const router = {
    navigate: (commands: unknown[]) => {
      navigated.push({ commands });
      return Promise.resolve(true);
    },
  };

  return {
    navigated,
    ...render(MyReservationsPage, {
      imports: [importAttendanceTestTransloco()],
      inputs: { today: 'today' in stub ? stub.today : '2026-06-08' },
      providers: [
        provideZonelessChangeDetection(),
        { provide: AttendanceGateway, useValue: gateway },
        { provide: Router, useValue: router },
        { provide: ActivatedRoute, useValue: {} },
      ],
    }),
  };
}

async function cancelReservation(user: UserEvent, room: string) {
  await user.click(
    await screen.findByRole('button', { name: new RegExp(`Cancel the reservation for ${room}`) }),
  );
  await user.click(await screen.findByRole('button', { name: 'Yes, cancel' }));
}

describe('MyReservationsPage', () => {
  it('lists upcoming and past reservations, distinguishing them', async () => {
    renderPage([upcoming, past]);

    expect(await screen.findByRole('heading', { name: 'Upcoming' })).toBeTruthy();
    expect(screen.getByRole('heading', { name: 'Past' })).toBeTruthy();
    expect(screen.getByText('A1')).toBeTruthy();
    expect(screen.getByText('Wednesday, June 10, 2026')).toBeTruthy();
    expect(screen.getByText('B1')).toBeTruthy();
  });

  it('offers cancel only on an upcoming reservation, not a past one', async () => {
    renderPage([upcoming, past]);

    expect(
      await screen.findByRole('button', { name: /Cancel the reservation for A1/ }),
    ).toBeTruthy();
    expect(screen.queryByRole('button', { name: /Cancel the reservation for B1/ })).toBeNull();
  });

  it('cancels an upcoming reservation, removes it, and announces', async () => {
    const user = userEvent.setup();
    let cancelledWith: { id: string; date: string } | undefined;
    renderPage([upcoming], {
      cancel: (id, date) => {
        cancelledWith = { id, date };
        return of(undefined);
      },
    });

    await cancelReservation(user, 'A1');

    expect(cancelledWith).toEqual({ id: 'res-up', date: '2026-06-10' });
    const announcement = await screen.findByText('Reservation cancelled.');
    expect(announcement.parentElement).toBe(document.activeElement);
    expect(screen.queryByText('A1')).toBeNull();
  });

  it('cancels nothing when the reservation is kept', async () => {
    const user = userEvent.setup();
    const cancel = vi.fn(() => of(undefined));
    renderPage([upcoming], { cancel });

    await user.click(await screen.findByRole('button', { name: /Cancel the reservation for A1/ }));
    await user.click(await screen.findByRole('button', { name: 'Keep reservation' }));

    expect(cancel).not.toHaveBeenCalled();
    expect(screen.getByText('A1')).toBeTruthy();
  });

  it('sends one request while a cancellation is unanswered', async () => {
    const user = userEvent.setup();
    const cancel = vi.fn(() => new Subject<void>());
    renderPage([upcoming, reservation('res-up-2', '2026-06-12', 'C1')], { cancel });
    await user.click(await screen.findByRole('button', { name: /Cancel the reservation for A1/ }));

    await user.dblClick(await screen.findByRole('button', { name: 'Yes, cancel' }));

    expect(cancel).toHaveBeenCalledTimes(1);
    expect(
      screen.getByRole<HTMLButtonElement>('button', { name: /Cancel the reservation for C1/ })
        .disabled,
    ).toBe(true);
  });

  it('surfaces a localized message when a cancel is rejected as past-immutable', async () => {
    const user = userEvent.setup();
    renderPage([upcoming], {
      cancel: () =>
        throwError(() => new HttpErrorResponse({ status: 422, error: { code: 'past_immutable' } })),
    });

    await cancelReservation(user, 'A1');

    const error = await screen.findByText('Past reservations cannot be changed.');
    expect(error.parentElement).toBe(document.activeElement);
    expect(screen.getByText('A1')).toBeTruthy();
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Yes, cancel' }).disabled).toBe(
      false,
    );
  });

  it('changes nothing when the reservation is kept after the warning', async () => {
    const user = userEvent.setup();
    const cancel = vi.fn(() => of(undefined));
    const { navigated } = renderPage([upcoming], { cancel });

    await user.click(await screen.findByRole('button', { name: 'Change' }));
    expect(await screen.findByText(/^Changing cancels this reservation now/)).toBeTruthy();
    await user.click(screen.getByRole('button', { name: 'Keep reservation' }));

    expect(cancel).not.toHaveBeenCalled();
    expect(navigated).toEqual([]);
  });

  it('changes a reservation by cancelling it and navigating to the reserve flow', async () => {
    const user = userEvent.setup();
    let cancelledWith: { id: string; date: string } | undefined;
    const { navigated } = renderPage([upcoming], {
      cancel: (id, date) => {
        cancelledWith = { id, date };
        return of(undefined);
      },
    });

    await user.click(await screen.findByRole('button', { name: 'Change' }));
    await user.click(await screen.findByRole('button', { name: 'Cancel and reserve again' }));

    expect(cancelledWith).toEqual({ id: 'res-up', date: '2026-06-10' });
    expect(navigated).toEqual([{ commands: ['..', 'reserve'] }]);
  });

  it('shows an empty state with a link to reserve, which navigates to the reserve flow', async () => {
    const user = userEvent.setup();
    const { navigated } = renderPage([]);

    expect(await screen.findByText('You have no reservations yet.')).toBeTruthy();
    await user.click(screen.getByRole('button', { name: 'Reserve a place' }));

    expect(navigated).toEqual([{ commands: ['..', 'reserve'] }]);
  });

  it('appends the next page when Load more is activated, then stops at the end', async () => {
    const user = userEvent.setup();
    const second = reservation('res-up-2', '2026-06-12', 'C1');
    renderPage([], {
      list: (cursor) =>
        of(cursor === undefined ? page([upcoming], 'cursor-2') : page([second], null)),
    });

    expect(await screen.findByText('A1')).toBeTruthy();
    expect(screen.queryByText('C1')).toBeNull();

    await user.click(screen.getByRole('button', { name: 'Load more' }));

    expect(await screen.findByText('C1')).toBeTruthy();
    expect(screen.getByText('End of list')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Load more' })).toBeNull();
  });

  it('offers to load more when every loaded reservation is cancelled', async () => {
    const user = userEvent.setup();
    renderPage([], {
      list: (cursor) =>
        of(cursor === undefined ? page([upcoming], 'cursor-2') : page([past], null)),
    });

    await cancelReservation(user, 'A1');

    await screen.findByText('Reservation cancelled.');
    expect(screen.queryByText('You have no reservations yet.')).toBeNull();
    await user.click(screen.getByRole('button', { name: 'Load more' }));
    expect(await screen.findByText('B1')).toBeTruthy();
  });

  it('keeps the loaded reservations when the next page fails and resumes on Try again', async () => {
    const user = userEvent.setup();
    const second = reservation('res-up-2', '2026-06-12', 'C1');
    const nextPages = [throwError(() => new Error('offline')), of(page([second], null))];
    renderPage([], {
      list: (cursor) =>
        cursor === undefined
          ? of(page([upcoming], 'cursor-2'))
          : (nextPages.shift() ?? of(page([]))),
    });

    await user.click(await screen.findByRole('button', { name: 'Load more' }));

    expect(await screen.findByText('We could not load more entries.')).toBeTruthy();
    expect(screen.getByText('A1')).toBeTruthy();
    expect(screen.queryByText('We could not load your reservations.')).toBeNull();

    await user.click(screen.getByRole('button', { name: 'Try again' }));

    expect(await screen.findByText('C1')).toBeTruthy();
    expect(screen.getByText('A1')).toBeTruthy();
    expect(screen.queryByText('We could not load more entries.')).toBeNull();
  });

  it('shows the full error when the first page fails', async () => {
    renderPage([], { list: () => throwError(() => new Error('offline')) });

    expect(await screen.findByText('We could not load your reservations.')).toBeTruthy();
    expect(screen.queryByText('You have no reservations yet.')).toBeNull();
    expect(screen.queryByText('Loading…')).toBeNull();
  });

  describe('left open past midnight', () => {
    beforeEach(() => stopClockBeforeMidnight());
    afterEach(() => vi.useRealTimers());

    it('moves the reservation of yesterday to the past ones', async () => {
      renderPage([reservation('res-today', '2026-06-08', 'A1')], { today: undefined });
      expect(await screen.findByText('A1')).toBeTruthy();
      expect(screen.queryByRole('heading', { name: 'Past' })).toBeNull();

      await passMidnight();

      expect(screen.getByRole('heading', { name: 'Past' })).toBeTruthy();
      expect(screen.queryByRole('button', { name: /Cancel the reservation for A1/ })).toBeNull();
    });
  });
});
