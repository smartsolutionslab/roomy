import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection } from '@angular/core';
import {
  AttendanceGateway,
  BookableOffice,
  MyReservation,
  OccupancyDay,
  OccupancyScope,
  officeId,
  reservationId,
  roomId,
} from '@roomy/attendance-api';
import type { Page } from '@roomy/shared-data-access';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { passMidnight, stopClockBeforeMidnight } from '../../testing/clock';
import { importAttendanceTestTransloco } from '../../testing/transloco';

import { OccupancyCalendar } from './occupancy-calendar';

const munich: BookableOffice = {
  id: officeId('o1'),
  name: 'Munich',
  rooms: [{ id: roomId('r1'), name: 'A1', capacity: 8 }],
};

const june10: OccupancyDay = {
  date: '2026-06-10',
  office: { officeId: officeId('o1'), name: 'Munich', occupied: 5, capacity: 13, isFull: false },
  rooms: [
    {
      roomId: roomId('r1'),
      name: 'A1',
      occupied: 5,
      capacity: 8,
      isFull: false,
      occupants: undefined,
    },
  ],
};

const myJune10: MyReservation = {
  id: reservationId('res1'),
  officeId: officeId('o1'),
  officeName: 'Munich',
  roomId: roomId('r1'),
  roomName: 'A1',
  date: '2026-06-10',
};

interface Stub {
  today?: string | undefined;
  occupancy?: (scope: OccupancyScope, from: string, to: string) => Observable<OccupancyDay[]>;
  offices?: () => Observable<BookableOffice[]>;
  mine?: (cursor?: string) => Observable<Page<MyReservation>>;
}

function reservationPage(
  items: MyReservation[],
  nextCursor: string | null = null,
): Page<MyReservation> {
  return { items, nextCursor };
}

const july1: OccupancyDay = {
  ...june10,
  date: '2026-07-01',
  office: { ...june10.office, occupied: 7 },
};

function renderPage(stub: Stub = {}) {
  const gateway = {
    listBookableOffices: stub.offices ?? (() => of([munich])),
    occupancy: stub.occupancy ?? (() => of([june10])),
    occupancyForOffice: () => of([]),
    reserve: () => of(undefined),
    myReservations: stub.mine ?? (() => of(reservationPage([myJune10]))),
    cancel: () => of(undefined),
  };

  return render(OccupancyCalendar, {
    imports: [importAttendanceTestTransloco()],
    inputs: { today: 'today' in stub ? stub.today : '2026-06-10' },
    providers: [
      provideZonelessChangeDetection(),
      { provide: AttendanceGateway, useValue: gateway },
    ],
  });
}

describe('OccupancyCalendar', () => {
  it('renders the month grid with localized month and weekday headers', async () => {
    const user = userEvent.setup();
    await renderPage();

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(await screen.findByRole('heading', { name: 'June 2026' })).toBeTruthy();
    expect(screen.getByRole('columnheader', { name: 'Mon' })).toBeTruthy();
    expect(screen.getByRole('columnheader', { name: 'Sun' })).toBeTruthy();
  });

  it("shows a day's occupancy figure and highlights the viewer's booked day", async () => {
    const user = userEvent.setup();
    const calls: { from: string; to: string }[] = [];
    await renderPage({
      occupancy: (_scope, from, to) => {
        calls.push({ from, to });
        return of([june10]);
      },
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(calls.at(-1)).toEqual({ from: '2026-06-01', to: '2026-06-30' });
    expect(await screen.findByText('5/13')).toBeTruthy();
    expect(screen.getByText('You have a reservation')).toBeTruthy();
    expect(screen.getByText('8')).toBeTruthy();
    expect(screen.queryByText('08')).toBeNull();
  });

  it('re-queries when navigating to the next month', async () => {
    const user = userEvent.setup();
    const calls: { from: string; to: string }[] = [];
    await renderPage({
      occupancy: (_scope, from, to) => {
        calls.push({ from, to });
        return of([]);
      },
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.click(screen.getByRole('button', { name: 'Next month' }));

    expect(calls.at(-1)).toEqual({ from: '2026-07-01', to: '2026-07-31' });
    expect(await screen.findByRole('heading', { name: 'July 2026' })).toBeTruthy();
  });

  it('tints the day cell by how occupied the office is, leaving days without a figure untinted', async () => {
    const user = userEvent.setup();
    const { container } = await renderPage();

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await screen.findByText('5/13');

    // Only the one day with a returned figure (2026-06-10) is tinted; the rest stay untinted.
    expect(container.querySelectorAll('td[style*="background-color"]').length).toBe(1);
  });

  it('reads all pages of the reservation history once, whatever the viewer selects', async () => {
    const user = userEvent.setup();
    const cursors: (string | undefined)[] = [];
    await renderPage({
      mine: (cursor) => {
        cursors.push(cursor);
        return of(
          cursor === undefined ? reservationPage([], 'cursor-2') : reservationPage([myJune10]),
        );
      },
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.click(screen.getByRole('radio', { name: 'A1' }));
    await user.click(screen.getByRole('button', { name: 'Next month' }));
    await user.click(screen.getByRole('button', { name: 'Previous month' }));

    expect(await screen.findByText('You have a reservation')).toBeTruthy();
    expect(cursors).toEqual([undefined, 'cursor-2']);
  });

  describe('while a month is loading', () => {
    async function renderWithPendingLoads() {
      const user = userEvent.setup();
      const responses: Subject<OccupancyDay[]>[] = [];
      await renderPage({
        occupancy: () => {
          const response = new Subject<OccupancyDay[]>();
          responses.push(response);
          return response;
        },
      });
      await user.click(await screen.findByRole('radio', { name: 'Munich' }));
      return { user, responses };
    }

    it('announces the load and marks the grid as busy until the figures arrive', async () => {
      const { responses } = await renderWithPendingLoads();

      expect(screen.getByText('Loading…').closest('[role="status"]')).not.toBeNull();
      expect(screen.getByRole('table').getAttribute('aria-busy')).toBe('true');

      responses[0].next([june10]);

      expect(await screen.findByText('5/13')).toBeTruthy();
      expect(screen.queryByText('Loading…')).toBeNull();
      expect(screen.getByRole('table').getAttribute('aria-busy')).toBe('false');
    });

    it('drops the figures of the previous scope', async () => {
      const { user, responses } = await renderWithPendingLoads();
      responses[0].next([june10]);
      await screen.findByText('5/13');

      await user.click(screen.getByRole('radio', { name: 'A1' }));

      expect(await screen.findByText('Loading…')).toBeTruthy();
      expect(screen.queryByText('5/13')).toBeNull();
    });

    it('cancels the load of a month the viewer has left', async () => {
      const { user, responses } = await renderWithPendingLoads();
      await user.click(screen.getByRole('button', { name: 'Next month' }));

      responses[1].next([july1]);
      responses[0].next([june10]);

      expect(await screen.findByText('7/13')).toBeTruthy();
      expect(responses[0].observed).toBe(false);
    });
  });

  it('is still loading while the reservations are missing', async () => {
    const user = userEvent.setup();
    const mine = new Subject<Page<MyReservation>>();
    await renderPage({ mine: () => mine });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    expect(await screen.findByText('5/13')).toBeTruthy();
    expect(screen.getByText('Loading…')).toBeTruthy();

    mine.next(reservationPage([myJune10]));
    mine.complete();

    expect(await screen.findByText('You have a reservation')).toBeTruthy();
    expect(screen.queryByText('Loading…')).toBeNull();
  });

  it('shows a failed month as an error, and loads it again on Try again', async () => {
    const user = userEvent.setup();
    const answers = [throwError(() => new HttpErrorResponse({ status: 503 })), of([june10])];
    let historyReads = 0;
    await renderPage({
      occupancy: () => answers.shift() ?? of([]),
      mine: () => {
        historyReads++;
        return of(reservationPage([myJune10]));
      },
    });
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect((await screen.findByText('We could not load the occupancy.')).getAttribute('role')).toBe(
      'alert',
    );
    await user.click(screen.getByRole('button', { name: 'Try again' }));

    expect(await screen.findByText('5/13')).toBeTruthy();
    expect(screen.queryByText('We could not load the occupancy.')).toBeNull();
    expect(screen.queryByRole('button', { name: 'Try again' })).toBeNull();
    expect(document.activeElement).toBe(screen.getByRole('heading', { name: 'June 2026' }));
    expect(historyReads).toBe(1);
  });

  it('says that the reservations are missing, and loads only them again on Try again', async () => {
    const user = userEvent.setup();
    const answers = [throwError(() => new Error('offline')), of(reservationPage([myJune10]))];
    let occupancyReads = 0;
    await renderPage({
      occupancy: () => {
        occupancyReads++;
        return of([june10]);
      },
      mine: () => answers.shift() ?? of(reservationPage([])),
    });
    expect(screen.queryByText('We could not load your reservations.')).toBeNull();
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(await screen.findByText('We could not load your reservations.')).toBeTruthy();
    expect(screen.getByText('5/13')).toBeTruthy();
    await user.click(screen.getByRole('button', { name: 'Try again' }));

    expect(await screen.findByText('You have a reservation')).toBeTruthy();
    expect(screen.queryByText('We could not load your reservations.')).toBeNull();
    expect(occupancyReads).toBe(1);
  });

  it('reloads the catalogue for an unknown office and does not offer to try again', async () => {
    const user = userEvent.setup();
    let catalogueReads = 0;
    await renderPage({
      offices: () => {
        catalogueReads++;
        return of([munich]);
      },
      occupancy: () =>
        throwError(() => new HttpErrorResponse({ status: 404, error: { code: 'unknown_office' } })),
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(await screen.findByText('That office or room is no longer available.')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Try again' })).toBeNull();
    expect(catalogueReads).toBe(2);
  });

  describe('left open past midnight', () => {
    beforeEach(() => {
      stopClockBeforeMidnight();
      vi.setSystemTime(new Date('2026-06-30T21:59:30Z'));
    });
    afterEach(() => vi.useRealTimers());

    it('moves on to the new month', async () => {
      const user = userEvent.setup();
      await renderPage({ today: undefined });
      await user.click(await screen.findByRole('radio', { name: 'Munich' }));
      expect(screen.getByRole('heading', { name: 'June 2026' })).toBeTruthy();

      await passMidnight();

      expect(screen.getByRole('heading', { name: 'July 2026' })).toBeTruthy();
    });
  });
});
