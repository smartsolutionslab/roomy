import { provideZonelessChangeDetection } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { DirectoryEmployee, EmployeesGateway, employeeId } from '@roomy/organization-api';
import type { Page } from '@roomy/shared-data-access';
import { render, screen, waitFor } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import { Subject } from 'rxjs';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { EmployeeDirectoryPage } from './employee-directory-page';

const ada: DirectoryEmployee = { id: employeeId('e1'), name: 'Ada Lovelace' };
const hannah: DirectoryEmployee = { id: employeeId('e2'), name: 'Hannah Schmidt' };
const hans: DirectoryEmployee = { id: employeeId('e3'), name: 'Hans Schmidt' };

function page(
  items: DirectoryEmployee[],
  nextCursor: string | null = null,
): Page<DirectoryEmployee> {
  return { items, nextCursor };
}

interface Request {
  readonly query: string;
  readonly cursor: string | undefined;
  readonly response: Subject<Page<DirectoryEmployee>>;
}

async function renderPage() {
  const user = userEvent.setup();
  const requests: Request[] = [];
  const list = (query: string, cursor?: string) => {
    const response = new Subject<Page<DirectoryEmployee>>();
    requests.push({ query, cursor, response });
    return response;
  };
  const { fixture } = await render(EmployeeDirectoryPage, {
    imports: [importOrganizationTestTransloco()],
    providers: [
      provideZonelessChangeDetection(),
      { provide: EmployeesGateway, useValue: { list } },
    ],
  });

  return {
    user,
    requests,
    fixture,
    answer: async (index: number, response: Page<DirectoryEmployee>) => {
      requests[index].response.next(response);
      await fixture.whenStable();
    },
    fail: async (index: number) => {
      requests[index].response.error(new Error('offline'));
      await fixture.whenStable();
    },
    search: async (text: string) => {
      const alreadySent = requests.length;
      await user.clear(searchField());
      if (text) await user.type(searchField(), text);
      await waitFor(() => expect(requests.length).toBe(alreadySent + 1));
    },
  };
}

const searchField = () =>
  screen.getByRole<HTMLInputElement>('searchbox', { name: 'Search by name' });
const listedNames = () =>
  screen.queryAllByRole('listitem').map((employee) => employee.textContent.trim());

describe('EmployeeDirectoryPage', () => {
  it('lists the employees by name and announces how many', async () => {
    const { requests, answer } = await renderPage();
    expect(screen.getByRole('heading', { name: 'Employees', level: 1 })).toBeTruthy();
    expect(screen.getByText('Loading employees…').getAttribute('role')).toBe('status');

    await answer(0, page([ada, hannah]));

    expect(listedNames()).toEqual(['Ada Lovelace', 'Hannah Schmidt']);
    expect(screen.getByText('Employees listed: 2').getAttribute('role')).toBe('status');
    expect(requests).toMatchObject([{ query: '', cursor: undefined }]);
  });

  it('shows the matches in the order of the answer, and the full list again once cleared', async () => {
    const { requests, answer, search } = await renderPage();
    await answer(0, page([ada, hannah, hans]));

    await search(' hanah ');
    await answer(1, page([hannah, hans]));

    expect(requests[1]).toMatchObject({ query: 'hanah', cursor: undefined });
    expect(listedNames()).toEqual(['Hannah Schmidt', 'Hans Schmidt']);
    expect(screen.getByText('Employees listed: 2')).toBeTruthy();

    await search('');
    await answer(2, page([ada, hannah, hans]));

    expect(requests[2]).toMatchObject({ query: '', cursor: undefined });
    expect(listedNames()).toEqual(['Ada Lovelace', 'Hannah Schmidt', 'Hans Schmidt']);
  });

  it('appends further matches of the same query', async () => {
    const { user, requests, answer, search } = await renderPage();
    await answer(0, page([ada]));
    await search('hanah');
    await answer(1, page([hannah], 'cursor-2'));
    expect(screen.getByText('Employees listed: 1, more available')).toBeTruthy();

    await user.click(screen.getByRole('button', { name: 'Load more' }));
    await answer(2, page([hans]));

    expect(requests[2]).toMatchObject({ query: 'hanah', cursor: 'cursor-2' });
    expect(listedNames()).toEqual(['Hannah Schmidt', 'Hans Schmidt']);
    expect(screen.getByText('Employees listed: 2')).toBeTruthy();
  });

  it('keeps the search field, its focus and the previous list while a search runs', async () => {
    const { answer, search } = await renderPage();
    await answer(0, page([ada]));
    const field = searchField();

    await search('han');

    expect(searchField()).toBe(field);
    expect(document.activeElement).toBe(field);
    expect(listedNames()).toEqual(['Ada Lovelace']);
    expect(screen.getByText('Loading employees…')).toBeTruthy();
  });

  it('ignores the late answer to an earlier query', async () => {
    const { answer, search } = await renderPage();
    await answer(0, page([ada]));

    await search('ada');
    await search('hans');
    await answer(2, page([hans]));
    await answer(1, page([ada]));

    expect(listedNames()).toEqual(['Hans Schmidt']);
  });

  it('tells an empty directory from a search without a match', async () => {
    const { answer, search } = await renderPage();
    await answer(0, page([]));
    expect(screen.getByText('There are no employees yet.')).toBeTruthy();

    await search('zzz');
    await answer(1, page([]));

    expect(screen.getByText('No employees match your search.')).toBeTruthy();
    expect(screen.queryByText('There are no employees yet.')).toBeNull();
  });

  it('shows an error when nothing could be loaded, and repeats the query on Try again', async () => {
    const { user, requests, answer, fail, search } = await renderPage();
    await answer(0, page([]));
    await search('han');

    await fail(1);

    expect(screen.getByText('We could not load the employees.').getAttribute('role')).toBe('alert');
    expect(screen.queryByText('No employees match your search.')).toBeNull();

    await user.click(screen.getByRole('button', { name: 'Try again' }));
    expect(document.activeElement).toBe(searchField());
    await answer(2, page([hannah]));

    expect(requests[2]).toMatchObject({ query: 'han', cursor: undefined });
    expect(listedNames()).toEqual(['Hannah Schmidt']);
    expect(screen.queryByText('We could not load the employees.')).toBeNull();
  });

  it('keeps the loaded employees when a further page fails', async () => {
    const { user, answer, fail } = await renderPage();
    await answer(0, page([ada], 'cursor-2'));
    await user.click(screen.getByRole('button', { name: 'Load more' }));

    await fail(1);

    expect(listedNames()).toEqual(['Ada Lovelace']);
    expect(screen.getByText('We could not load more entries.')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Try again' })).toBeTruthy();
  });

  it('is available in German', async () => {
    const { answer, fixture } = await renderPage();
    await answer(0, page([ada], 'cursor-2'));

    fixture.debugElement.injector.get(TranslocoService).setActiveLang('de');
    await fixture.whenStable();

    expect(screen.getByRole('heading', { name: 'Mitarbeiter' })).toBeTruthy();
    const field = screen.getByRole<HTMLInputElement>('searchbox', { name: 'Nach Namen suchen' });
    expect(field.placeholder).toBe('Namen eingeben');
    expect(screen.getByText('Angezeigte Mitarbeiter: 1, weitere vorhanden')).toBeTruthy();
  });
});
