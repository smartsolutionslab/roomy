import { provideZonelessChangeDetection } from '@angular/core';
import {
  AttendanceGateway,
  BookableOffice,
  Employee,
  MyReservation,
  RoomAvailability,
  employeeId,
  officeId,
  reservationId,
  roomId,
} from '@roomy/attendance-api';
import type { Page } from '@roomy/shared-data-access';
import { fireEvent, render, screen, waitFor } from '@testing-library/angular';
import userEvent, { type UserEvent } from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { stopClockBeforeMidnight } from '../../testing/clock';
import { importAttendanceTestTransloco } from '../../testing/transloco';

import { OnBehalfPage } from './on-behalf-page';

const ada: Employee = { id: employeeId('e1'), name: 'Ada' };
const hannah: Employee = { id: employeeId('e2'), name: 'Hannah' };

const munich: BookableOffice = {
  id: officeId('o1'),
  name: 'Munich',
  rooms: [{ id: roomId('r1'), name: 'A1', capacity: 8 }],
};

const allFree: RoomAvailability[] = [
  { roomId: roomId('r1'), occupied: 0, capacity: 8, isFull: false },
];

const adasUpcoming: MyReservation = {
  id: reservationId('res1'),
  officeId: officeId('o1'),
  officeName: 'Munich',
  roomId: roomId('r1'),
  roomName: 'A1',
  date: '2026-06-10',
};

function page<T>(items: T[], nextCursor: string | null = null): Page<T> {
  return { items, nextCursor };
}

interface Stub {
  employees?: (query?: string, cursor?: string) => Observable<Page<Employee>>;
  reservationsFor?: (employee: string, cursor?: string) => Observable<Page<MyReservation>>;
  cancel?: (reservation: string, date: string) => Observable<void>;
  reserve?: (...args: unknown[]) => Observable<unknown>;
}

function renderPage(stub: Stub = {}) {
  const gateway = {
    listEmployees: stub.employees ?? (() => of(page([ada]))),
    reservationsFor: stub.reservationsFor ?? (() => of(page([adasUpcoming]))),
    cancel: stub.cancel ?? (() => of(undefined)),
    listBookableOffices: () => of([munich]),
    occupancyForOffice: () => of(allFree),
    reserve: stub.reserve ?? (() => of(reservationId('res9'))),
    myReservations: () => of(page<MyReservation>([])),
  };

  return render(OnBehalfPage, {
    imports: [importAttendanceTestTransloco()],
    inputs: { today: '2026-06-08' },
    providers: [
      provideZonelessChangeDetection(),
      { provide: AttendanceGateway, useValue: gateway },
    ],
  });
}

// Pick an employee through the search combobox: open it, then click the named match.
async function pickEmployee(user: UserEvent, name: string) {
  await user.click(await screen.findByRole('combobox', { name: 'Employee' }));
  await user.click(await screen.findByRole('option', { name }));
}

describe('OnBehalfPage', () => {
  it('lists employees and prompts before one is chosen', async () => {
    const user = userEvent.setup();
    await renderPage();

    await user.click(await screen.findByRole('combobox', { name: 'Employee' }));
    expect(await screen.findByRole('option', { name: 'Ada' })).toBeTruthy();
    expect(
      screen.getByText('Select an employee to reserve or cancel on their behalf.'),
    ).toBeTruthy();
    // The embedded reserve flow is not shown until an employee is chosen.
    expect(screen.queryByRole('heading', { name: 'Reserve a place' })).toBeNull();
  });

  it("shows the embedded reserve flow and the employee's reservations once chosen", async () => {
    const user = userEvent.setup();
    await renderPage();

    await pickEmployee(user, 'Ada');

    expect(await screen.findByRole('heading', { name: 'Reserve a place' })).toBeTruthy();
    expect(screen.getByRole('heading', { name: 'Their reservations' })).toBeTruthy();
    expect(screen.getByRole('button', { name: /Cancel the reservation for A1/ })).toBeTruthy();
  });

  it('has one page heading, with the embedded reserve flow below it', async () => {
    const user = userEvent.setup();
    const { container } = await renderPage();
    await pickEmployee(user, 'Ada');
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));

    const headings = screen
      .getAllByRole('heading')
      .map((heading) => `${heading.tagName} ${heading.textContent?.trim()}`);
    expect(headings).toEqual([
      'H1 Reserve on behalf',
      'H2 Reserve a place',
      'H3 Rooms',
      'H2 Their reservations',
      'H3 Upcoming',
    ]);
    expect(container.querySelectorAll('.roomy-page--content, .roomy-page--form').length).toBe(1);
  });

  it('reserves on behalf of the chosen employee (onBehalfOf is passed)', async () => {
    const user = userEvent.setup();
    let received: unknown[] | undefined;
    await renderPage({
      reservationsFor: () => of(page<MyReservation>([])),
      reserve: (...args: unknown[]) => {
        received = args;
        return of(reservationId('res9'));
      },
    });

    await pickEmployee(user, 'Ada');
    await user.click(await screen.findByRole('radio', { name: 'Munich' }));
    await user.selectOptions(screen.getByRole('combobox', { name: 'Day' }), '2026-06-08');
    await user.click(await screen.findByRole('button', { name: /A1/ }));
    await user.click(screen.getByRole('button', { name: 'Reserve' }));

    expect(received).toEqual(['r1', '2026-06-08', 'e1']);
  });

  it("cancels the employee's upcoming reservation and announces", async () => {
    const user = userEvent.setup();
    let cancelledWith: { id: string; date: string } | undefined;
    await renderPage({
      cancel: (reservation, date) => {
        cancelledWith = { id: reservation, date };
        return of(undefined);
      },
    });

    await pickEmployee(user, 'Ada');
    await user.click(await screen.findByRole('button', { name: /Cancel the reservation for A1/ }));
    await user.click(await screen.findByRole('button', { name: 'Yes, cancel' }));

    expect(cancelledWith).toEqual({ id: 'res1', date: '2026-06-10' });
    const announcement = await screen.findByText('Reservation cancelled.');
    expect(announcement.parentElement).toBe(document.activeElement);
  });

  it("cancels nothing when the employee's reservation is kept", async () => {
    const user = userEvent.setup();
    const cancel = vi.fn(() => of(undefined));
    await renderPage({ cancel });
    await pickEmployee(user, 'Ada');

    await user.click(await screen.findByRole('button', { name: /Cancel the reservation for A1/ }));
    await user.click(await screen.findByRole('button', { name: 'Keep reservation' }));

    expect(cancel).not.toHaveBeenCalled();
    expect(screen.getByRole('button', { name: /Cancel the reservation for A1/ })).toBeTruthy();
  });

  it('leaves the focus alone when another employee was picked before the answer', async () => {
    const user = userEvent.setup();
    const answer = new Subject<void>();
    await renderPage({
      employees: () => of(page([ada, hannah])),
      reservationsFor: (employee) =>
        of(page<MyReservation>(employee === ada.id ? [adasUpcoming] : [])),
      cancel: () => answer,
    });
    await pickEmployee(user, 'Ada');
    await user.click(await screen.findByRole('button', { name: /Cancel the reservation for A1/ }));
    await user.click(await screen.findByRole('button', { name: 'Yes, cancel' }));

    await pickEmployee(user, 'Hannah');
    answer.next();

    expect(await screen.findByText('Reservation cancelled.')).toBeTruthy();
    expect(document.activeElement).toBe(screen.getByRole('combobox', { name: 'Employee' }));
  });

  it('shows an empty state when there are no employees', async () => {
    await renderPage({ employees: () => of(page<Employee>([])) });

    expect(await screen.findByText('There are no employees yet.')).toBeTruthy();
  });

  it("appends the next page of the chosen employee's reservations on Load more", async () => {
    const user = userEvent.setup();
    const later: MyReservation = {
      ...adasUpcoming,
      id: reservationId('res2'),
      roomName: 'C1',
      date: '2026-06-12',
    };
    await renderPage({
      reservationsFor: (_employee, cursor) =>
        of(cursor === undefined ? page([adasUpcoming], 'cursor-2') : page([later], null)),
    });

    await pickEmployee(user, 'Ada');
    expect(await screen.findByText('A1')).toBeTruthy();
    expect(screen.queryByText('C1')).toBeNull();

    await user.click(screen.getByRole('button', { name: 'Load more' }));

    expect(await screen.findByText('C1')).toBeTruthy();
  });

  it('offers to load more when every loaded reservation of the employee is cancelled', async () => {
    const user = userEvent.setup();
    await renderPage({ reservationsFor: () => of(page([adasUpcoming], 'cursor-2')) });
    await pickEmployee(user, 'Ada');

    await user.click(await screen.findByRole('button', { name: /Cancel the reservation for A1/ }));
    await user.click(await screen.findByRole('button', { name: 'Yes, cancel' }));

    await screen.findByText('Reservation cancelled.');
    expect(screen.queryByText('This employee has no reservations.')).toBeNull();
    expect(screen.getByRole('button', { name: 'Load more' })).toBeTruthy();
  });

  it("keeps the chosen employee's reservations when their next page fails and resumes on Try again", async () => {
    const user = userEvent.setup();
    const later: MyReservation = {
      ...adasUpcoming,
      id: reservationId('res2'),
      roomName: 'C1',
      date: '2026-06-12',
    };
    const nextPages = [throwError(() => new Error('offline')), of(page([later], null))];
    await renderPage({
      reservationsFor: (_employee, cursor) =>
        cursor === undefined
          ? of(page([adasUpcoming], 'cursor-2'))
          : (nextPages.shift() ?? of(page([]))),
    });

    await pickEmployee(user, 'Ada');
    await user.click(await screen.findByRole('button', { name: 'Load more' }));

    expect(await screen.findByText('We could not load more entries.')).toBeTruthy();
    expect(screen.getByText('A1')).toBeTruthy();

    await user.click(screen.getByRole('button', { name: 'Try again' }));

    expect(await screen.findByText('C1')).toBeTruthy();
    expect(screen.queryByText('We could not load more entries.')).toBeNull();
  });

  it("shows an error, not an empty list, when the chosen employee's reservations fail to load", async () => {
    const user = userEvent.setup();
    await renderPage({ reservationsFor: () => throwError(() => new Error('offline')) });

    await pickEmployee(user, 'Ada');

    expect(await screen.findByText('We could not load the reservations.')).toBeTruthy();
    expect(screen.queryByText('This employee has no reservations.')).toBeNull();
  });

  it('shows the full error when the directory fails to load', async () => {
    await renderPage({ employees: () => throwError(() => new Error('offline')) });

    expect(await screen.findByText('We could not load the employees.')).toBeTruthy();
    expect(screen.queryByText('There are no employees yet.')).toBeNull();
    expect(screen.queryByText('Loading…')).toBeNull();
  });

  it('offers a labelled search combobox for the employee directory', async () => {
    await renderPage();

    expect(await screen.findByRole('combobox', { name: 'Employee' })).toBeTruthy();
  });

  it('narrows the directory by name, passing the query to the gateway', async () => {
    const user = userEvent.setup();
    const queries: string[] = [];
    await renderPage({
      employees: (query) => {
        queries.push(query ?? '');
        return of(page(query ? [hannah] : [ada]));
      },
    });

    const search = await screen.findByRole('combobox', { name: 'Employee' });
    await user.click(search);
    expect(await screen.findByRole('option', { name: 'Ada' })).toBeTruthy();

    await user.type(search, 'han');

    // A search replaces the list, so once Hannah is present the unmatched Ada is gone.
    expect(await screen.findByRole('option', { name: 'Hannah' })).toBeTruthy();
    expect(screen.queryByRole('option', { name: 'Ada' })).toBeNull();
    expect(queries).toContain('han');
  });

  it('restores the full directory when the search is cleared', async () => {
    const user = userEvent.setup();
    await renderPage({
      employees: (query) => of(page(query ? [hannah] : [ada])),
    });

    const search = await screen.findByRole('combobox', { name: 'Employee' });
    await user.type(search, 'han');
    expect(await screen.findByRole('option', { name: 'Hannah' })).toBeTruthy();

    await user.clear(search);

    expect(await screen.findByRole('option', { name: 'Ada' })).toBeTruthy();
  });

  it('shows a no-match message and keeps the search box when nothing matches', async () => {
    const user = userEvent.setup();
    await renderPage({
      employees: (query) => of(page(query ? [] : [ada])),
    });

    await user.type(await screen.findByRole('combobox', { name: 'Employee' }), 'zzz');

    expect(await screen.findByText('No employees match your search.')).toBeTruthy();
    // The search box stays so the query can be refined or cleared.
    expect(screen.getByRole('combobox', { name: 'Employee' })).toBeTruthy();
  });

  describe('when a search has more matches than one page', () => {
    // jsdom has no layout, so every scroll event is one at the end of the list.
    async function searchAndScroll(nextPages: Observable<Page<Employee>>[]) {
      const user = userEvent.setup();
      const requests: { query?: string; cursor?: string }[] = [];
      await renderPage({
        employees: (query, cursor) => {
          if (!query) return of(page([ada]));
          requests.push({ query, cursor });
          return cursor === undefined
            ? of(page([hannah], 'cursor-2'))
            : (nextPages.shift() ?? of(page<Employee>([])));
        },
      });
      await user.type(await screen.findByRole('combobox', { name: 'Employee' }), 'han');
      await screen.findByRole('option', { name: 'Hannah' });
      expect(screen.getByText('Employees listed: 1, more available')).toBeTruthy();
      fireEvent.scroll(screen.getByRole('listbox'));
      return { user, requests };
    }

    it('appends the next matches while the list is scrolled and announces the count', async () => {
      const { requests } = await searchAndScroll([
        of(page([{ id: employeeId('e3'), name: 'Johanna' }])),
      ]);

      expect(await screen.findByRole('option', { name: 'Johanna' })).toBeTruthy();
      expect(screen.getAllByRole('option').map((option) => option.textContent.trim())).toEqual([
        'Hannah',
        'Johanna',
      ]);
      expect(screen.getByText('Employees listed: 2')).toBeTruthy();
      expect(requests).toEqual([
        { query: 'han', cursor: undefined },
        { query: 'han', cursor: 'cursor-2' },
      ]);
    });

    it('repeats a failed page only on Try again', async () => {
      const { user, requests } = await searchAndScroll([
        throwError(() => new Error('offline')),
        of(page([{ id: employeeId('e3'), name: 'Johanna' }])),
      ]);
      await screen.findByText('We could not load the employees.');

      fireEvent.scroll(screen.getByRole('listbox'));
      expect(requests).toHaveLength(2);

      await user.click(screen.getByRole('button', { name: 'Try again' }));

      expect(await screen.findByRole('option', { name: 'Johanna' })).toBeTruthy();
      expect(requests.at(-1)).toEqual({ query: 'han', cursor: 'cursor-2' });
    });
  });

  describe('while a search waits to be sent', () => {
    beforeEach(() => stopClockBeforeMidnight());
    afterEach(() => vi.useRealTimers());

    it('keeps an employee picked in the meantime and does not send the search', async () => {
      const user = userEvent.setup();
      const queries: string[] = [];
      await renderPage({
        employees: (query) => {
          queries.push(query ?? '');
          return of(page([ada, hannah]));
        },
      });
      await user.type(await screen.findByRole('combobox', { name: 'Employee' }), 'a');
      await user.click(screen.getByRole('option', { name: 'Ada' }));

      vi.advanceTimersByTime(1_000);

      expect(await screen.findByRole('heading', { name: 'Their reservations' })).toBeTruthy();
      expect(queries).toEqual(['']);
    });
  });

  describe('while a search is in flight', () => {
    // The unfiltered directory answers at once; every search waits for the test to answer it.
    async function renderWithPendingSearches(directory: Employee[] = [ada]) {
      const user = userEvent.setup();
      const searches: { query: string; response: Subject<Page<Employee>> }[] = [];
      let initialLoad = true;
      await renderPage({
        employees: (query) => {
          if (initialLoad) {
            initialLoad = false;
            return of(page(directory));
          }
          const response = new Subject<Page<Employee>>();
          searches.push({ query: query ?? '', response });
          return response;
        },
      });
      const searchField = await screen.findByRole<HTMLInputElement>('combobox', {
        name: 'Employee',
      });

      return {
        user,
        searches,
        searchField,
        search: async (text: string) => {
          const alreadySent = searches.length;
          await user.type(searchField, text);
          await waitFor(() => expect(searches.length).toBe(alreadySent + 1));
        },
      };
    }

    it('keeps the search field, its focus and its text, and swaps the results in place', async () => {
      const { searches, searchField, search } = await renderWithPendingSearches();

      await search('ha');

      expect(screen.getByRole('combobox', { name: 'Employee' })).toBe(searchField);
      expect(document.activeElement).toBe(searchField);
      expect(searchField.value).toBe('ha');
      expect(screen.getByText('Searching for employees…')).toBeTruthy();
      expect(screen.getByRole('option', { name: 'Ada' })).toBeTruthy();

      searches[0].response.next(page([hannah]));

      expect(await screen.findByRole('option', { name: 'Hannah' })).toBeTruthy();
      expect(screen.queryByRole('option', { name: 'Ada' })).toBeNull();
      expect(screen.queryByText('Searching for employees…')).toBeNull();

      await search('n');

      expect(searches.map((sent) => sent.query)).toEqual(['ha', 'han']);
      expect(screen.getByRole('combobox', { name: 'Employee' })).toBe(searchField);
      expect(document.activeElement).toBe(searchField);
      expect(searchField.value).toBe('han');
    });

    it('ignores the late response of an earlier query', async () => {
      const { searches, search } = await renderWithPendingSearches();

      await search('a');
      await search('nna');
      searches[1].response.next(page([hannah]));
      searches[0].response.next(page([ada]));

      expect(await screen.findByRole('option', { name: 'Hannah' })).toBeTruthy();
      expect(screen.queryByRole('option', { name: 'Ada' })).toBeNull();
    });

    it('makes no claim about matches or the directory until the response arrives', async () => {
      const { user, searches, searchField, search } = await renderWithPendingSearches();

      await search('zzz');
      searches[0].response.next(page<Employee>([]));
      expect(await screen.findByText('No employees match your search.')).toBeTruthy();

      await search('z');
      expect(screen.queryByText('No employees match your search.')).toBeNull();
      searches[1].response.next(page<Employee>([]));
      await screen.findByText('No employees match your search.');

      await user.clear(searchField);
      await waitFor(() => expect(searches.length).toBe(3));
      expect(screen.queryByText('There are no employees yet.')).toBeNull();
    });

    it('keeps an employee picked from the previous results when the new ones arrive', async () => {
      const { user, searches, search } = await renderWithPendingSearches();

      await search('ha');
      await user.click(screen.getByRole('option', { name: 'Ada' }));
      expect(await screen.findByRole('heading', { name: 'Reserve a place' })).toBeTruthy();

      searches[0].response.next(page<Employee>([]));

      // The answered search is applied once the empty result reaches the picker.
      await user.click(screen.getByRole('combobox', { name: 'Employee' }));
      await waitFor(() => expect(screen.queryByRole('option', { name: 'Ada' })).toBeNull());
      expect(screen.getByRole('heading', { name: 'Reserve a place' })).toBeTruthy();
      expect(screen.getByRole('heading', { name: 'Their reservations' })).toBeTruthy();
    });

    it('keeps the search field when the search fails and repeats the query on Try again', async () => {
      const { user, searches, searchField, search } = await renderWithPendingSearches([]);

      await search('han');
      searches[0].response.error(new Error('offline'));

      expect(await screen.findByText('We could not load the employees.')).toBeTruthy();
      expect(screen.getByRole('combobox', { name: 'Employee' })).toBe(searchField);
      expect(screen.queryByText('No employees match your search.')).toBeNull();

      await user.click(screen.getByRole('button', { name: 'Try again' }));

      expect(searches.map((sent) => sent.query)).toEqual(['han', 'han']);
      expect(document.activeElement).toBe(searchField);

      searches[1].response.next(page([hannah]));

      expect(await screen.findByRole('option', { name: 'Hannah' })).toBeTruthy();
      expect(screen.queryByText('We could not load the employees.')).toBeNull();
    });
  });
});
