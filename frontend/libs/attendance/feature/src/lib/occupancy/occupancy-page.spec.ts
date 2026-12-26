import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import {
  AttendanceGateway,
  BookableOffice,
  OccupancyDay,
  OccupancyScope,
  employeeId,
  officeId,
  roomId,
} from '@roomy/attendance-api';
import { fireEvent, render, screen, within } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { passMidnight, stopClockBeforeMidnight } from '../../testing/clock';
import { importAttendanceTestTransloco } from '../../testing/transloco';

import { OccupancyPage } from './occupancy-page';

const munich: BookableOffice = {
  id: officeId('o1'),
  name: 'Munich',
  rooms: [
    { id: roomId('r1'), name: 'A1', capacity: 8 },
    { id: roomId('r2'), name: 'B1', capacity: 5 },
  ],
};

const todayDay: OccupancyDay = {
  date: '2026-06-08',
  office: { officeId: officeId('o1'), name: 'Munich', occupied: 9, capacity: 13, isFull: false },
  rooms: [
    {
      roomId: roomId('r1'),
      name: 'A1',
      occupied: 8,
      capacity: 8,
      isFull: true,
      occupants: [{ employeeId: employeeId('e1'), name: 'Ada' }],
    },
    {
      roomId: roomId('r2'),
      name: 'B1',
      occupied: 1,
      capacity: 5,
      isFull: false,
      occupants: [{ employeeId: employeeId('e2'), name: 'Ben' }],
    },
  ],
};

const futureDay: OccupancyDay = {
  date: '2026-06-15',
  office: { officeId: officeId('o1'), name: 'Munich', occupied: 2, capacity: 13, isFull: false },
  rooms: [
    {
      roomId: roomId('r1'),
      name: 'A1',
      occupied: 2,
      capacity: 8,
      isFull: false,
      occupants: undefined,
    },
    {
      roomId: roomId('r2'),
      name: 'B1',
      occupied: 0,
      capacity: 5,
      isFull: false,
      occupants: undefined,
    },
  ],
};

interface Stub {
  today?: string | undefined;
  list?: () => Observable<BookableOffice[]>;
  occupancy?: (scope: OccupancyScope, from: string, to: string) => Observable<OccupancyDay[]>;
}

function renderPage(offices: BookableOffice[], stub: Stub = {}) {
  const gateway = {
    listBookableOffices: stub.list ?? (() => of(offices)),
    occupancy: stub.occupancy ?? (() => of([todayDay])),
    occupancyForOffice: () => of([]),
    reserve: () => of(undefined),
    myReservations: () => of({ items: [], nextCursor: null }),
    cancel: () => of(undefined),
  };

  return render(OccupancyPage, {
    imports: [importAttendanceTestTransloco()],
    inputs: { today: 'today' in stub ? stub.today : '2026-06-08' },
    providers: [
      provideZonelessChangeDetection(),
      { provide: AttendanceGateway, useValue: gateway },
    ],
  });
}

describe('OccupancyPage', () => {
  it('shows the office rollup and per-room figures for the chosen office and day', async () => {
    const user = userEvent.setup();
    const calls: { scope: OccupancyScope; from: string; to: string }[] = [];
    await renderPage([munich], {
      occupancy: (scope, from, to) => {
        calls.push({ scope, from, to });
        return of([todayDay]);
      },
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(calls.at(-1)).toEqual({
      scope: { officeId: 'o1' },
      from: '2026-06-08',
      to: '2026-06-08',
    });
    expect(await screen.findByText('Office: 9 of 13 occupied')).toBeTruthy();
    expect(screen.getByText('8 of 8 occupied')).toBeTruthy();
    expect(screen.getByText('1 of 5 occupied')).toBeTruthy();
    expect(screen.getByText('Full')).toBeTruthy();
  });

  it('queries a room scope when a specific room is chosen', async () => {
    const user = userEvent.setup();
    const calls: { scope: OccupancyScope }[] = [];
    await renderPage([munich], {
      occupancy: (scope) => {
        calls.push({ scope });
        return of([todayDay]);
      },
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.click(screen.getByRole('radio', { name: 'B1' }));

    expect(calls.at(-1)?.scope).toEqual({ roomId: 'r2' });
  });

  it('requests a whole-month range for the month preset and lists every returned day', async () => {
    const user = userEvent.setup();
    const calls: { from: string; to: string }[] = [];
    await renderPage([munich], {
      occupancy: (_scope, from, to) => {
        calls.push({ from, to });
        return of([todayDay, futureDay]);
      },
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.click(screen.getByRole('radio', { name: 'Month' }));

    expect(calls.at(-1)).toEqual({ from: '2026-06-01', to: '2026-06-30' });
    expect(await screen.findByRole('heading', { name: 'Monday, June 8, 2026' })).toBeTruthy();
    expect(screen.getByRole('heading', { name: 'Monday, June 15, 2026' })).toBeTruthy();
  });

  it('offers the ranges as tiles, with the day chosen first', async () => {
    const user = userEvent.setup();
    await renderPage([munich]);
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    const range = within(screen.getByRole('radiogroup', { name: 'Range' }));
    const chosen = () =>
      range.getAllByRole('radio', { checked: true }).map((tile) => tile.textContent?.trim());
    expect(range.getAllByRole('radio').map((tile) => tile.textContent?.trim())).toEqual([
      'Day',
      'Week',
      'Month',
    ]);
    expect(chosen()).toEqual(['Day']);

    await user.click(range.getByRole('radio', { name: 'Week' }));

    expect(chosen()).toEqual(['Week']);
  });

  it('switches the day headings with the active language', async () => {
    const user = userEvent.setup();
    const { fixture } = await renderPage([munich]);
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    fixture.debugElement.injector.get(TranslocoService).setActiveLang('de');

    expect(await screen.findByRole('heading', { name: 'Montag, 8. Juni 2026' })).toBeTruthy();
  });

  it('shows occupant names only where the response carries them', async () => {
    const user = userEvent.setup();
    await renderPage([munich], { occupancy: () => of([todayDay, futureDay]) });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(await screen.findByText('Ada')).toBeTruthy();
    expect(screen.getByText('Ben')).toBeTruthy();
    // Only today's two rooms carry occupants; the future day shows counts only.
    expect(screen.getAllByText('Booked').length).toBe(2);
  });

  it('shows an empty state when nothing is in the catalogue', async () => {
    await renderPage([]);

    expect(await screen.findByText('No offices or rooms are available yet.')).toBeTruthy();
  });

  it('surfaces a localized message when the scope is unknown', async () => {
    const user = userEvent.setup();
    await renderPage([munich], {
      occupancy: () =>
        throwError(() => new HttpErrorResponse({ status: 404, error: { code: 'unknown_office' } })),
    });

    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    expect(await screen.findByText('That office or room is no longer available.')).toBeTruthy();
  });

  describe('while a load is running', () => {
    async function renderWithPendingLoads() {
      const user = userEvent.setup();
      const responses: Subject<OccupancyDay[]>[] = [];
      await renderPage([munich], {
        occupancy: () => {
          const response = new Subject<OccupancyDay[]>();
          responses.push(response);
          return response;
        },
      });
      await user.click(await screen.findByRole('radio', { name: 'Munich' }));
      return { user, responses };
    }

    it('ignores the late response of an earlier selection', async () => {
      const { user, responses } = await renderWithPendingLoads();
      await user.click(screen.getByRole('radio', { name: 'Week' }));

      responses[1].next([futureDay]);
      responses[0].next([todayDay]);

      expect(await screen.findByText('Office: 2 of 13 occupied')).toBeTruthy();
      expect(screen.queryByText('Office: 9 of 13 occupied')).toBeNull();
    });

    it('announces the load instead of showing the figures of the previous selection', async () => {
      const { user, responses } = await renderWithPendingLoads();
      expect(screen.getByText('Loading…').closest('[role="status"]')).not.toBeNull();
      responses[0].next([todayDay]);
      expect(await screen.findByText('Office: 9 of 13 occupied')).toBeTruthy();
      expect(screen.queryByText('Loading…')).toBeNull();

      await user.click(screen.getByRole('radio', { name: 'Week' }));

      expect(await screen.findByText('Loading…')).toBeTruthy();
      expect(screen.queryByText('Office: 9 of 13 occupied')).toBeNull();
    });

    it('recovers from a failed load with the next selection', async () => {
      const { user, responses } = await renderWithPendingLoads();
      responses[0].error(new HttpErrorResponse({ status: 503 }));
      expect(await screen.findByText('We could not load the occupancy.')).toBeTruthy();

      await user.click(screen.getByRole('radio', { name: 'Week' }));
      responses[1].next([todayDay]);

      expect(await screen.findByText('Office: 9 of 13 occupied')).toBeTruthy();
      expect(screen.queryByText('We could not load the occupancy.')).toBeNull();
    });
  });

  it('goes back to today when the date is cleared', async () => {
    const user = userEvent.setup();
    const calls: string[] = [];
    await renderPage([munich], {
      occupancy: (_scope, from) => {
        calls.push(from);
        return of([todayDay]);
      },
    });
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    const dateField = screen.getByLabelText<HTMLInputElement>('Date');
    fireEvent.change(dateField, { target: { value: '2026-06-15' } });
    fireEvent.change(dateField, { target: { value: '' } });

    expect(calls).toEqual(['2026-06-08', '2026-06-15', '2026-06-08']);
    expect(dateField.value).toBe('2026-06-08');

    fireEvent.change(dateField, { target: { value: '' } });
    expect(dateField.value).toBe('2026-06-08');
  });

  describe('left open past midnight', () => {
    beforeEach(() => stopClockBeforeMidnight());
    afterEach(() => vi.useRealTimers());

    it('shows the new day', async () => {
      const user = userEvent.setup();
      const calls: string[] = [];
      await renderPage([munich], {
        today: undefined,
        occupancy: (_scope, from) => {
          calls.push(from);
          return of([todayDay]);
        },
      });
      await user.click(await screen.findByRole('radio', { name: 'Munich' }));

      await passMidnight();

      expect(calls).toEqual(['2026-06-08', '2026-06-09']);
      expect(screen.getByLabelText<HTMLInputElement>('Date').value).toBe('2026-06-09');
    });
  });
});
