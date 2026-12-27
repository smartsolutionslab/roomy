import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection } from '@angular/core';
import { EmployeesGateway, HireEmployeeDetails } from '@roomy/organization-api';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { HireEmployeePage } from './hire-employee-page';

interface GatewayStub {
  hire?: (details: HireEmployeeDetails) => Observable<void>;
}

function renderPage(stub: GatewayStub = {}) {
  const calls: HireEmployeeDetails[] = [];
  const gateway = {
    hire: (details: HireEmployeeDetails) => {
      calls.push(details);
      return (stub.hire ?? (() => of(undefined)))(details);
    },
  };

  return render(HireEmployeePage, {
    imports: [importOrganizationTestTransloco()],
    providers: [provideZonelessChangeDetection(), { provide: EmployeesGateway, useValue: gateway }],
  }).then((view) => ({ ...view, calls }));
}

async function fillValidHire() {
  await userEvent.type(screen.getByLabelText('Display name'), 'Ada Lovelace');
  await userEvent.type(screen.getByLabelText('Work email'), 'ada@example.com');
  await userEvent.selectOptions(screen.getByLabelText('Role'), 'Employee');
  await userEvent.type(screen.getByLabelText('Initial password'), 'first-password');
}

describe('HireEmployeePage', () => {
  it('hires a colleague with the entered details and reports provisioning started', async () => {
    const { calls } = await renderPage();

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(calls).toEqual([
      {
        displayName: 'Ada Lovelace',
        email: 'ada@example.com',
        role: 'Employee',
        initialPassword: 'first-password',
      },
    ]);
    // The acknowledgement says provisioning started — not that the account is ready to use.
    expect(screen.getByText(/was hired/i)).toBeTruthy();
  });

  it('clears the form after a successful hire', async () => {
    await renderPage();

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect((screen.getByLabelText('Display name') as HTMLInputElement).value).toBe('');
    expect((screen.getByLabelText('Initial password') as HTMLInputElement).value).toBe('');
    expect((screen.getByLabelText('Role') as HTMLSelectElement).value).toBe('');
  });

  it('sends the administrator role when chosen', async () => {
    const { calls } = await renderPage();

    await userEvent.type(screen.getByLabelText('Display name'), 'Grace Hopper');
    await userEvent.type(screen.getByLabelText('Work email'), 'grace@example.com');
    await userEvent.selectOptions(screen.getByLabelText('Role'), 'Administrator');
    await userEvent.type(screen.getByLabelText('Initial password'), 'first-password');
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(calls[0]?.role).toBe('Administrator');
  });

  it('does not call the API while required fields are missing', async () => {
    const { calls } = await renderPage();

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(calls).toEqual([]);
  });

  it('does not call the API for a malformed email', async () => {
    const { calls } = await renderPage();

    await userEvent.type(screen.getByLabelText('Display name'), 'Ada Lovelace');
    await userEvent.type(screen.getByLabelText('Work email'), 'not-an-email');
    await userEvent.selectOptions(screen.getByLabelText('Role'), 'Employee');
    await userEvent.type(screen.getByLabelText('Initial password'), 'first-password');
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(calls).toEqual([]);
  });

  it('shows a validation error and does not claim a hire when the server rejects it (400)', async () => {
    await renderPage({
      hire: () => throwError(() => new HttpErrorResponse({ status: 400 })),
    });

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getByText('Please check the details and try again.')).toBeTruthy();
    expect(screen.queryByText(/was hired/i)).toBeNull();
  });

  it('shows a generic failure on an unexpected error', async () => {
    await renderPage({
      hire: () => throwError(() => new HttpErrorResponse({ status: 500 })),
    });

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getByText('We could not complete the hire. Please try again.')).toBeTruthy();
    expect(screen.queryByText(/was hired/i)).toBeNull();
  });

  it('hires a colleague once when the form is submitted again before the answer', async () => {
    const answer = new Subject<void>();
    const { calls } = await renderPage({ hire: () => answer });
    await fillValidHire();

    const submit = screen.getByRole<HTMLButtonElement>('button', { name: 'Hire' });
    await userEvent.dblClick(submit);
    await userEvent.type(screen.getByLabelText('Display name'), '{Enter}');
    submit.form?.dispatchEvent(new Event('submit'));

    expect(submit.disabled).toBe(true);
    expect(calls).toHaveLength(1);

    answer.next();

    expect(await screen.findByText(/was hired/i)).toBeTruthy();
    expect(submit.disabled).toBe(false);
  });

  it('keeps the entered values and can be sent again after a failure', async () => {
    const hire = vi
      .fn()
      .mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 500 })))
      .mockReturnValueOnce(of(undefined));
    await renderPage({ hire });
    await fillValidHire();

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));
    expect(screen.getByLabelText<HTMLInputElement>('Display name').value).toBe('Ada Lovelace');
    expect(screen.queryAllByRole('alert')).toHaveLength(1);

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));
    expect(screen.getByText(/was hired/i)).toBeTruthy();
    expect(screen.queryAllByRole('alert')).toHaveLength(0);
  });

  it('follows the error code of a rejected hire', async () => {
    await renderPage({
      hire: () =>
        throwError(
          () =>
            new HttpErrorResponse({
              status: 422,
              error: { code: 'bad_request', message: 'Raw backend text.' },
            }),
        ),
    });

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getByText('Please check the details and try again.')).toBeTruthy();
    expect(screen.queryByText(/Raw backend text/)).toBeNull();
  });

  it('says that the email is taken and keeps the entered details', async () => {
    await renderPage({
      hire: () =>
        throwError(
          () => new HttpErrorResponse({ status: 409, error: { code: 'employee.email_taken' } }),
        ),
    });

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getAllByRole('alert').map((alert) => alert.textContent?.trim())).toEqual([
      'An employee with this work email already exists.',
    ]);
    expect(screen.getByLabelText<HTMLInputElement>('Work email').value).toBe('ada@example.com');
    expect(screen.queryByText(/was hired/i)).toBeNull();
  });

  it('shows a generic failure on any other conflict', async () => {
    await renderPage({
      hire: () =>
        throwError(
          () => new HttpErrorResponse({ status: 409, error: { code: 'concurrent_change' } }),
        ),
    });

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getByText('We could not complete the hire. Please try again.')).toBeTruthy();
  });

  it('has its live region before there is a result', async () => {
    await renderPage();
    const region = screen.getByRole('status');
    expect(region.textContent?.trim()).toBe('');

    await fillValidHire();
    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getByRole('status')).toBe(region);
    expect(region.textContent).toContain('Ada Lovelace was hired.');
  });

  it('describes every invalid field by its own error', async () => {
    await renderPage();

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    const errors = {
      'Display name': 'A display name is required.',
      'Work email': 'A valid work email is required.',
      Role: 'Please choose a role.',
      'Initial password': 'An initial password is required.',
    };
    for (const [label, message] of Object.entries(errors)) {
      const field = screen.getByLabelText(label);
      expect(field.getAttribute('aria-invalid')).toBe('true');
      const description = document.getElementById(field.getAttribute('aria-describedby') ?? '');
      expect(description?.textContent?.trim()).toBe(message);
    }
  });

  it('counts a name of only spaces as missing', async () => {
    const { calls } = await renderPage();
    await fillValidHire();
    await userEvent.clear(screen.getByLabelText('Display name'));
    await userEvent.type(screen.getByLabelText('Display name'), '   ');

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getByText('A display name is required.')).toBeTruthy();
    expect(calls).toEqual([]);
  });

  it.each([
    { password: '1234567', message: 'The initial password must have at least 8 characters.' },
    { password: '         ', message: 'An initial password is required.' },
  ])('says why the password "$password" is not accepted', async ({ password, message }) => {
    const { calls } = await renderPage();
    await fillValidHire();
    await userEvent.clear(screen.getByLabelText('Initial password'));
    await userEvent.type(screen.getByLabelText('Initial password'), password);

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(screen.getAllByRole('alert').map((alert) => alert.textContent?.trim())).toEqual([
      message,
    ]);
    expect(calls).toEqual([]);
  });

  it('accepts a password of exactly eight characters', async () => {
    const { calls } = await renderPage();
    await fillValidHire();
    await userEvent.clear(screen.getByLabelText('Initial password'));
    await userEvent.type(screen.getByLabelText('Initial password'), '12345678');

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(calls).toHaveLength(1);
  });

  it('shows and hides the password and announces which one it is', async () => {
    await renderPage();
    const password = screen.getByLabelText<HTMLInputElement>('Initial password');
    await userEvent.type(password, 'first-password');
    expect(password.type).toBe('password');

    const toggle = screen.getByRole('button', { name: 'Show password', pressed: false });
    await userEvent.click(toggle);
    expect(password.type).toBe('text');
    expect(password.value).toBe('first-password');
    expect(toggle.getAttribute('aria-pressed')).toBe('true');

    await userEvent.click(toggle);
    expect(password.type).toBe('password');
    expect(toggle.getAttribute('aria-pressed')).toBe('false');
  });

  it('hides the password again when the form is sent, and never spell-checks it', async () => {
    await renderPage({ hire: () => new Subject<void>() });
    await fillValidHire();
    const password = screen.getByLabelText<HTMLInputElement>('Initial password');
    await userEvent.click(screen.getByRole('button', { name: 'Show password' }));
    expect(password.getAttribute('spellcheck')).toBe('false');

    await userEvent.click(screen.getByRole('button', { name: 'Hire' }));

    expect(password.type).toBe('password');
  });
});
