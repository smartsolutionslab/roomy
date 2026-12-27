import { Component, provideZonelessChangeDetection, viewChild } from '@angular/core';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { CreateOfficeForm, NewOffice } from './create-office-form';

@Component({
  imports: [CreateOfficeForm],
  template: `<roomy-create-office-form
    [pending]="pending"
    [errorKey]="errorKey"
    (save)="saved.push($event)"
  />`,
})
class HostComponent {
  readonly form = viewChild.required(CreateOfficeForm);
  pending = false;
  errorKey: string | null = null;
  saved: NewOffice[] = [];
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    imports: [importOrganizationTestTransloco()],
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

describe('CreateOfficeForm', () => {
  it('renders the heading, the name and location fields, and the submit button', async () => {
    await renderHost();

    expect(screen.getByRole('heading', { name: 'Add an office' })).toBeTruthy();
    expect(screen.getByLabelText('Name')).toBeTruthy();
    expect(screen.getByLabelText('Location')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Create office' })).toBeTruthy();
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('emits the new office', async () => {
    const { fixture } = await renderHost();

    await userEvent.type(screen.getByLabelText('Name'), 'Munich');
    await userEvent.type(screen.getByLabelText('Location'), 'Munich, DE');
    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));

    expect(fixture.componentInstance.saved).toEqual([{ name: 'Munich', location: 'Munich, DE' }]);
  });

  it('asks for each missing field instead of saving', async () => {
    const { fixture } = await renderHost();
    await userEvent.type(screen.getByLabelText('Location'), '  ');

    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));

    expect(
      screen.getByRole('textbox', { name: 'Name', description: 'An office name is required.' }),
    ).toBeTruthy();
    expect(
      screen.getByRole('textbox', { name: 'Location', description: 'A location is required.' }),
    ).toBeTruthy();
    expect(fixture.componentInstance.saved).toEqual([]);
  });

  it('shows why creating the office failed', async () => {
    await renderHost({ errorKey: 'organization.edit.nameConflict' });

    expect(screen.getByText('An office with that name already exists.')).toBeTruthy();
  });

  it('disables the submit button while the office is being created', async () => {
    await renderHost({ pending: true });

    const submit = screen.getByRole<HTMLButtonElement>('button', { name: 'Create office' });
    expect(submit.disabled).toBe(true);
  });

  it('is empty and without errors after a reset', async () => {
    const { fixture } = await renderHost();
    await userEvent.type(screen.getByLabelText('Name'), 'Munich');
    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));
    expect(screen.getByRole('alert')).toBeTruthy();

    fixture.componentInstance.form().reset();
    await fixture.whenStable();

    expect(screen.getByLabelText<HTMLInputElement>('Name').value).toBe('');
    expect(screen.queryByRole('alert')).toBeNull();
  });
});
