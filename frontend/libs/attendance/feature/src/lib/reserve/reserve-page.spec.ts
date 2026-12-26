import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import {
  AttendanceGateway,
  BookableOffice,
  OfficeId,
  ReservationId,
  RoomAvailability,
  RoomId,
  employeeId,
  officeId,
  reservationId,
  roomId,
} from '@roomy/attendance-api';
import { render, screen } from '@testing-library/angular';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { passMidnight, stopClockBeforeMidnight } from '../../testing/clock';
import { importAttendanceTestTransloco } from '../../testing/transloco';

import { ReservePage } from './reserve-page';

const munich: BookableOffice = {
  id: officeId('o1'),
  name: 'Munich',
  rooms: [
    { id: roomId('r1'), name: 'A1', capacity: 8 },
    { id: roomId('r2'), name: 'B1', capacity: 5 },
  ],
};

const allFree: RoomAvailability[] = [
  { roomId: roomId('r1'), occupied: 0, capacity: 8, isFull: false },
  { roomId: roomId('r2'), occupied: 0, capacity: 5, isFull: false },
];

interface Stub {
  today?: string | undefined;
  list?: () => Observable<BookableOffice[]>;
  occupancy?: (office: OfficeId, day: string) => Observable<RoomAvailability[]>;
  reserve?: (room: RoomId, date: string) => Observable<ReservationId>;
}

function renderPage(offices: BookableOffice[], stub: Stub = {}) {
  const gateway = {
    listBookableOffices: stub.list ?? (() => of(offices)),
    occupancyForOffice: stub.occupancy ?? (() => of<RoomAvailability[]>([])),
    reserve: stub.reserve ?? (() => of(reservationId('res1'))),
    myReservations: () => of([]),
    cancel: () => of(undefined),
  };

  return render(ReservePage, {
    imports: [importAttendanceTestTransloco()],
    inputs: { today: 'today' in stub ? stub.today : '2026-06-08' },
    providers: [
      provideZonelessChangeDetection(),
      { provide: AttendanceGateway, useValue: gateway },
    ],
  });
}

describe('ReservePage', () => {
  it('lists the bookable offices in the office picker', async () => {
    await renderPage([munich]);

    expect(await screen.findByRole('radio', { name: 'Munich' })).toBeTruthy();
  });

  it('is headed as a page of its own by default', async () => {
    const user = userEvent.setup();
    await renderPage([munich]);
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(screen.getByRole('heading', { name: 'Reserve a place', level: 1 })).toBeTruthy();
    expect(screen.getByRole('heading', { name: 'Rooms', level: 2 })).toBeTruthy();
  });

  it('shows an empty state when nothing is bookable', async () => {
    await renderPage([]);

    expect(await screen.findByText('No offices or rooms are available to book yet.')).toBeTruthy();
  });

  it('offers only bookable days — today is offered, the weekend is not', async () => {
    await renderPage([munich]);

    const dayPicker = (await screen.findByRole('combobox', { name: 'Day' })) as HTMLSelectElement;
    const offered = Array.from(dayPicker.options).map((option) => option.value);
    expect(offered).toContain('2026-06-08');
    expect(offered).not.toContain('2026-06-13');
  });

  it('shows each room with its remaining places and lets nobody choose a full room', async () => {
    const user = userEvent.setup();
    await renderPage([munich], {
      occupancy: () =>
        of<RoomAvailability[]>([
          { roomId: roomId('r1'), occupied: 8, capacity: 8, isFull: true },
          { roomId: roomId('r2'), occupied: 1, capacity: 5, isFull: false },
        ]),
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');

    expect(await screen.findByText('Full')).toBeTruthy();
    expect(screen.getByText('4 of 5 free')).toBeTruthy();
    const confirm = screen.getByRole<HTMLButtonElement>('button', { name: 'Reserve' });
    await user.click(screen.getByRole('button', { name: /A1/ }));
    expect(confirm.disabled).toBe(true);

    await user.click(screen.getByRole('button', { name: /B1/ }));
    expect(confirm.disabled).toBe(false);
  });

  it('shows an availability bar for each room only once the day reveals availability', async () => {
    const user = userEvent.setup();
    const { container } = await renderPage([munich], { occupancy: () => of(allFree) });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    // No day chosen yet → availability unknown → no bars, only the capacity figure.
    expect(container.querySelectorAll('roomy-usage-bar').length).toBe(0);

    await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
    await screen.findByText('8 of 8 free');

    expect(container.querySelectorAll('roomy-usage-bar').length).toBe(2);
    expect(
      (container.querySelector('.usage-bar__fill') as HTMLElement).getAttribute('style'),
    ).toContain('inline-size');
  });

  it('reserves the chosen room for the chosen day and announces success', async () => {
    const user = userEvent.setup();
    let reservedWith: { room: string; date: string } | undefined;
    const { fixture } = await renderPage([munich], {
      occupancy: () => of(allFree),
      reserve: (room, date) => {
        reservedWith = { room, date };
        return of(reservationId('res1'));
      },
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
    await user.click(await screen.findByRole('button', { name: /A1/ }));
    await user.click(screen.getByRole('button', { name: 'Reserve' }));

    expect(reservedWith).toEqual({ room: 'r1', date: '2026-06-08' });
    expect(await screen.findByText('Reserved A1 for Monday, June 8, 2026.')).toBeTruthy();

    fixture.debugElement.injector.get(TranslocoService).setActiveLang('de');

    expect(await screen.findByText('A1 für Montag, 8. Juni 2026 reserviert.')).toBeTruthy();
  });

  const rejections: ReadonlyArray<readonly [number, string, string]> = [
    [409, 'room_full', 'That room is full for the chosen day.'],
    [409, 'already_reserved_today', 'You already have a reservation that day.'],
    [422, 'not_bookable', 'Only working days within the next two weeks can be booked.'],
    [404, 'unknown_room', 'That room is no longer available.'],
    [409, 'concurrency_retry_exhausted', 'Someone just took the last place. Please try again.'],
  ];

  it.each(rejections)(
    'surfaces a localized message when reserve is rejected (%i %s)',
    async (status, code, message) => {
      const user = userEvent.setup();
      await renderPage([munich], {
        occupancy: () => of(allFree),
        reserve: () => throwError(() => new HttpErrorResponse({ status, error: { code } })),
      });

      await user.click(await screen.findByRole('radio', { name: 'Munich' }));
      await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
      await user.click(await screen.findByRole('button', { name: /A1/ }));
      await user.click(screen.getByRole('button', { name: 'Reserve' }));

      expect(await screen.findByText(message)).toBeTruthy();
    },
  );

  async function chooseRoomA1(user: UserEvent) {
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
    await user.click(await screen.findByRole('button', { name: /A1/ }));
  }

  it('sends one request while a reservation is unanswered, and allows another after a failure', async () => {
    const user = userEvent.setup();
    const answers: Subject<ReservationId>[] = [];
    await renderPage([munich], {
      occupancy: () => of(allFree),
      reserve: () => {
        const answer = new Subject<ReservationId>();
        answers.push(answer);
        return answer;
      },
    });
    await chooseRoomA1(user);
    const confirm = screen.getByRole<HTMLButtonElement>('button', { name: 'Reserve' });

    await user.dblClick(confirm);

    expect(answers.length).toBe(1);
    expect(confirm.disabled).toBe(true);

    answers[0].error(new HttpErrorResponse({ status: 500 }));

    expect(
      await screen.findByText('We could not reserve the place. Please try again.'),
    ).toBeTruthy();
    expect(confirm.disabled).toBe(false);
  });

  it.each([
    [409, 'room_full'],
    [404, 'unknown_room'],
  ])('lets go of the room after %i %s', async (status, code) => {
    const user = userEvent.setup();
    await renderPage([munich], {
      occupancy: () => of(allFree),
      reserve: () => throwError(() => new HttpErrorResponse({ status, error: { code } })),
    });
    await chooseRoomA1(user);

    await user.click(screen.getByRole('button', { name: 'Reserve' }));

    expect(await screen.findByRole('alert')).toBeTruthy();
    expect(screen.getByRole('button', { name: /A1/ }).getAttribute('aria-pressed')).toBe('false');
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Reserve' }).disabled).toBe(true);
  });

  it('keeps another room chosen while the rejection was on its way', async () => {
    const user = userEvent.setup();
    const answer = new Subject<ReservationId>();
    await renderPage([munich], { occupancy: () => of(allFree), reserve: () => answer });
    await chooseRoomA1(user);
    await user.click(screen.getByRole('button', { name: 'Reserve' }));

    await user.click(screen.getByRole('button', { name: /B1/ }));
    answer.error(new HttpErrorResponse({ status: 409, error: { code: 'room_full' } }));

    expect(await screen.findByText('That room is full for the chosen day.')).toBeTruthy();
    expect(screen.getByRole('button', { name: /B1/ }).getAttribute('aria-pressed')).toBe('true');
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Reserve' }).disabled).toBe(false);
  });

  it('reserves on behalf of another employee when onBehalfOf is set', async () => {
    const user = userEvent.setup();
    let received: unknown[] | undefined;
    const gateway = {
      listBookableOffices: () => of([munich]),
      occupancyForOffice: () => of(allFree),
      reserve: (...args: unknown[]) => {
        received = args;
        return of(reservationId('res1'));
      },
      myReservations: () => of([]),
      cancel: () => of(undefined),
    };

    await render(ReservePage, {
      imports: [importAttendanceTestTransloco()],
      inputs: { today: '2026-06-08', onBehalfOf: employeeId('e9') },
      providers: [
        provideZonelessChangeDetection(),
        { provide: AttendanceGateway, useValue: gateway },
      ],
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
    await user.click(await screen.findByRole('button', { name: /A1/ }));
    await user.click(screen.getByRole('button', { name: 'Reserve' }));

    expect(received).toEqual(['r1', '2026-06-08', 'e9']);
  });

  describe('while the availability is loading', () => {
    async function renderWithPendingAvailability() {
      const user = userEvent.setup();
      const responses: Subject<RoomAvailability[]>[] = [];
      await renderPage([munich], {
        occupancy: () => {
          const response = new Subject<RoomAvailability[]>();
          responses.push(response);
          return response;
        },
      });
      await user.click(await screen.findByRole('radio', { name: 'Munich' }));
      await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
      return { user, responses };
    }

    const partlyTaken: RoomAvailability[] = [
      { roomId: roomId('r1'), occupied: 3, capacity: 8, isFull: false },
    ];

    it('ignores the late response for an earlier day', async () => {
      const { user, responses } = await renderWithPendingAvailability();
      await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-09');

      responses[1].next(partlyTaken);
      responses[0].next(allFree);

      expect(await screen.findByText('5 of 8 free')).toBeTruthy();
      expect(screen.queryByText('8 of 8 free')).toBeNull();
    });

    it('ignores the availability requested before a reservation', async () => {
      const { user, responses } = await renderWithPendingAvailability();
      await user.click(screen.getByRole('button', { name: /A1/ }));
      await user.click(screen.getByRole('button', { name: 'Reserve' }));

      responses[1].next(partlyTaken);
      responses[0].next(allFree);

      expect(await screen.findByText('5 of 8 free')).toBeTruthy();
      expect(screen.queryByText('8 of 8 free')).toBeNull();
    });

    it('lets go of a chosen room that turns out to be full', async () => {
      const { user, responses } = await renderWithPendingAvailability();
      await user.click(screen.getByRole('button', { name: /A1/ }));
      const confirm = screen.getByRole<HTMLButtonElement>('button', { name: 'Reserve' });
      expect(confirm.disabled).toBe(false);

      responses[0].next([{ roomId: roomId('r1'), occupied: 8, capacity: 8, isFull: true }]);

      expect(await screen.findByText('Full')).toBeTruthy();
      expect(confirm.disabled).toBe(true);
    });

    it('shows the capacity when a load fails, and the availability of the next day', async () => {
      const { user, responses } = await renderWithPendingAvailability();
      responses[0].error(new Error('offline'));
      expect(await screen.findByText('8 places')).toBeTruthy();

      await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-09');
      responses[1].next(partlyTaken);

      expect(await screen.findByText('5 of 8 free')).toBeTruthy();
    });
  });

  describe('left open past midnight', () => {
    beforeEach(() => stopClockBeforeMidnight());
    afterEach(() => vi.useRealTimers());

    it('no longer offers yesterday and drops it as the chosen day', async () => {
      const user = userEvent.setup();
      await renderPage([munich], {
        today: undefined,
        occupancy: () => of(allFree),
      });
      await user.click(await screen.findByRole('radio', { name: 'Munich' }));
      await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
      await user.click(screen.getByRole('button', { name: /A1/ }));
      const confirm = screen.getByRole<HTMLButtonElement>('button', { name: 'Reserve' });
      expect(confirm.disabled).toBe(false);

      await passMidnight();

      const dayPicker = screen.getByRole<HTMLSelectElement>('combobox', { name: 'Day' });
      const offered = Array.from(dayPicker.options).map((option) => option.value);
      expect(offered).not.toContain('2026-06-08');
      expect(offered).toContain('2026-06-09');
      expect(confirm.disabled).toBe(true);
    });

    it('keeps a chosen day that can still be booked', async () => {
      const user = userEvent.setup();
      await renderPage([munich], { today: undefined });
      await screen.findByRole('radio', { name: 'Munich' });
      await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-10');

      await passMidnight();

      expect(screen.getByRole<HTMLSelectElement>('combobox', { name: 'Day' }).value).toBe(
        '2026-06-10',
      );
    });
  });
});
