import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection } from '@angular/core';
import { AdminUser, AdminUsersGateway, UserId, userId } from '@roomy/identity-api';
import type { Page } from '@roomy/shared-data-access';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { importIdentityTestTransloco } from '../../testing/transloco';

import { AdminUsersPage } from './admin-users-page';

const employee: AdminUser = {
  userId: userId('a3f1c2d4-0000-7000-8000-000000000002'),
  email: 'grace@roomy.test',
  displayName: 'Grace Hopper',
  role: 'employee',
  status: 'active',
};

const administrator: AdminUser = {
  userId: userId('a3f1c2d4-0000-7000-8000-000000000003'),
  email: 'ada@roomy.test',
  displayName: 'Ada Lovelace',
  role: 'administrator',
  status: 'active',
};

function page(items: AdminUser[], nextCursor: string | null = null): Page<AdminUser> {
  return { items, nextCursor };
}

function renderPage(
  accounts: AdminUser[],
  grant: (user: UserId) => Observable<void> = () => of(undefined),
  getAll: (cursor?: string) => Observable<Page<AdminUser>> = () => of(page(accounts)),
) {
  return render(AdminUsersPage, {
    imports: [importIdentityTestTransloco()],
    providers: [
      provideZonelessChangeDetection(),
      {
        provide: AdminUsersGateway,
        useValue: { getAll, grantAdministrator: grant },
      },
    ],
  });
}

describe('AdminUsersPage', () => {
  it('lists each account with its name, email and localized role and status', async () => {
    await renderPage([employee]);

    expect(await screen.findByText('Grace Hopper')).toBeTruthy();
    expect(screen.getByText('grace@roomy.test')).toBeTruthy();
    expect(screen.getByText('Employee')).toBeTruthy();
    expect(screen.getByText('Active')).toBeTruthy();
  });

  it('shows an empty state when there are no accounts', async () => {
    await renderPage([]);

    expect(await screen.findByText('No accounts yet.')).toBeTruthy();
  });

  it('asks for confirmation before granting administrator', async () => {
    const grant = vi.fn(() => of<void>(undefined));
    await renderPage([employee], grant);

    await userEvent.click(await screen.findByRole('button', { name: 'Grant administrator' }));

    expect(await screen.findByRole('button', { name: 'Confirm' })).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Grant administrator' })).toBeNull();
    expect(grant).not.toHaveBeenCalled();
  });

  it('restores the grant action and makes no request when the confirmation is cancelled', async () => {
    const grant = vi.fn(() => of<void>(undefined));
    await renderPage([employee], grant);

    await userEvent.click(await screen.findByRole('button', { name: 'Grant administrator' }));
    await userEvent.click(await screen.findByRole('button', { name: 'Cancel' }));

    expect(await screen.findByRole('button', { name: 'Grant administrator' })).toBeTruthy();
    expect(grant).not.toHaveBeenCalled();
  });

  it('grants administrator on confirmation and announces the new role in the row', async () => {
    const grant = vi.fn(() => of<void>(undefined));
    await renderPage([employee], grant);

    await userEvent.click(await screen.findByRole('button', { name: 'Grant administrator' }));
    await userEvent.click(await screen.findByRole('button', { name: 'Confirm' }));

    expect(await screen.findByText('Administrator')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Grant administrator' })).toBeNull();
    expect(grant).toHaveBeenCalledTimes(1);

    expect(await screen.findByText('Granted administrator to Grace Hopper.')).toBeTruthy();
  });

  it('keeps the row unchanged and announces an error when granting fails', async () => {
    await renderPage([employee], () => throwError(() => new Error('gateway error')));

    await userEvent.click(await screen.findByRole('button', { name: 'Grant administrator' }));
    await userEvent.click(await screen.findByRole('button', { name: 'Confirm' }));

    expect(
      await screen.findByText('We could not grant administrator. Please try again.'),
    ).toBeTruthy();
    expect(screen.getByText('Employee')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Grant administrator' })).toBeTruthy();
  });

  it('offers no grant action for an account that is already an administrator', async () => {
    await renderPage([administrator]);

    expect(await screen.findByText('Ada Lovelace')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Grant administrator' })).toBeNull();
    expect(screen.queryByRole('button', { name: 'Confirm' })).toBeNull();
    expect(screen.getByRole('cell', { name: 'No actions' })).toBeTruthy();
  });

  it('grants once and starts no other grant until the answer arrives', async () => {
    const answer = new Subject<void>();
    const grant = vi.fn(() => answer);
    const joan: AdminUser = {
      ...employee,
      userId: userId('a3f1c2d4-0000-7000-8000-000000000004'),
      displayName: 'Joan Clarke',
    };
    await renderPage([employee, joan], grant);

    await userEvent.click(screen.getAllByRole('button', { name: 'Grant administrator' })[0]);
    const confirm = screen.getByRole<HTMLButtonElement>('button', { name: 'Confirm' });
    await userEvent.dblClick(confirm);

    expect(grant).toHaveBeenCalledTimes(1);
    const buttons = screen.getAllByRole<HTMLButtonElement>('button');
    expect(
      buttons.filter((button) => !button.disabled).map((button) => button.textContent?.trim()),
    ).toEqual([]);

    answer.next();

    expect(await screen.findByText('Granted administrator to Grace Hopper.')).toBeTruthy();
    const other = screen.getByRole<HTMLButtonElement>('button', { name: 'Grant administrator' });
    expect(other.disabled).toBe(false);
  });

  it('has its live region before there is a result', async () => {
    await renderPage([employee]);
    const [region] = screen.getAllByRole('status');
    expect(region.textContent?.trim()).toBe('');

    await userEvent.click(screen.getByRole('button', { name: 'Grant administrator' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm' }));

    expect(screen.getAllByRole('status')[0]).toBe(region);
    expect(region.textContent).toContain('Granted administrator to Grace Hopper.');
  });

  it.each([
    { outcome: 'success', grant: () => of(undefined), message: /Granted administrator/ },
    {
      outcome: 'failure',
      grant: () => throwError(() => new HttpErrorResponse({ status: 500 })),
      message: /We could not grant administrator/,
    },
  ])('moves focus to the message after a $outcome', async ({ grant, message }) => {
    await renderPage([employee], grant);

    await userEvent.click(screen.getByRole('button', { name: 'Grant administrator' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm' }));

    expect(document.activeElement).not.toBe(document.body);
    expect(document.activeElement?.textContent).toMatch(message);
    expect(document.activeElement?.contains(screen.getByRole('table'))).toBe(false);
  });

  it('says that the account no longer exists when that is why the grant was rejected', async () => {
    const error = { code: 'user.not_found', message: 'Raw backend text.' };
    await renderPage([employee], () =>
      throwError(() => new HttpErrorResponse({ status: 404, error })),
    );

    await userEvent.click(screen.getByRole('button', { name: 'Grant administrator' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm' }));

    expect(screen.getByText('This account no longer exists. Please reload the page.')).toBeTruthy();
    expect(screen.queryByText('We could not grant administrator. Please try again.')).toBeNull();
  });

  it('appends the next page of accounts when Load more is activated, then stops at the end', async () => {
    const user = userEvent.setup();
    await renderPage(
      [],
      () => of(undefined),
      (cursor) =>
        of(cursor === undefined ? page([employee], 'cursor-2') : page([administrator], null)),
    );

    expect(await screen.findByText('Grace Hopper')).toBeTruthy();
    expect(screen.queryByText('Ada Lovelace')).toBeNull();

    await user.click(screen.getByRole('button', { name: 'Load more' }));

    expect(await screen.findByText('Ada Lovelace')).toBeTruthy();
    expect(screen.getByText('End of list')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Load more' })).toBeNull();
  });

  it('keeps the loaded accounts when the next page fails and resumes on Try again', async () => {
    const user = userEvent.setup();
    const nextPages = [throwError(() => new Error('offline')), of(page([administrator], null))];
    await renderPage(
      [],
      () => of(undefined),
      (cursor) =>
        cursor === undefined
          ? of(page([employee], 'cursor-2'))
          : (nextPages.shift() ?? of(page([]))),
    );

    await user.click(await screen.findByRole('button', { name: 'Load more' }));

    expect(await screen.findByText('We could not load more entries.')).toBeTruthy();
    expect(screen.getByText('Grace Hopper')).toBeTruthy();
    expect(screen.queryByText('We could not load the accounts.')).toBeNull();

    await user.click(screen.getByRole('button', { name: 'Try again' }));

    expect(await screen.findByText('Ada Lovelace')).toBeTruthy();
    expect(screen.getByText('Grace Hopper')).toBeTruthy();
    expect(screen.queryByText('We could not load more entries.')).toBeNull();
  });

  it('shows the full error when the first page fails', async () => {
    await renderPage(
      [],
      () => of(undefined),
      () => throwError(() => new Error('offline')),
    );

    expect(await screen.findByText('We could not load the accounts.')).toBeTruthy();
    expect(screen.queryByText('No accounts yet.')).toBeNull();
    expect(screen.queryByText('Loading accounts…')).toBeNull();
  });
});
