import { Component, provideZonelessChangeDetection } from '@angular/core';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { TextEditor } from './text-editor';

@Component({
  imports: [TextEditor],
  template: `<roomy-text-editor
    label="New name"
    requiredMessage="An office name is required."
    value="Berlin"
    [pending]="pending"
    [errorKey]="errorKey"
    (save)="saved.push($event)"
    (cancelEdit)="cancelled = cancelled + 1"
  />`,
})
class HostComponent {
  pending = false;
  errorKey: string | null = null;
  saved: string[] = [];
  cancelled = 0;
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    imports: [importOrganizationTestTransloco()],
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

describe('TextEditor', () => {
  it('starts with the current value and emits the changed one on save', async () => {
    const { fixture } = await renderHost();
    const field = screen.getByLabelText<HTMLInputElement>('New name');
    expect(field.value).toBe('Berlin');

    await userEvent.type(field, ' HQ');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(fixture.componentInstance.saved).toEqual(['Berlin HQ']);
  });

  it.each(['', '   '])('asks for a value instead of saving "%s"', async (blank) => {
    const { fixture } = await renderHost();
    const field = screen.getByLabelText('New name');
    await userEvent.clear(field);
    if (blank) await userEvent.type(field, blank);
    expect(screen.queryByRole('alert')).toBeNull();

    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(screen.getByRole('alert').textContent).toContain('An office name is required.');
    expect(
      screen.getByRole('textbox', { name: 'New name', description: 'An office name is required.' }),
    ).toBe(field);
    expect(fixture.componentInstance.saved).toEqual([]);

    await userEvent.type(field, 'Munich');
    expect(screen.queryByRole('alert')).toBeNull();
  });

  it('shows why saving failed', async () => {
    await renderHost({ errorKey: 'organization.edit.error' });

    expect(screen.getByText('We could not save the change. Please try again.')).toBeTruthy();
  });

  it('emits a cancel', async () => {
    const { fixture } = await renderHost();

    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));

    expect(fixture.componentInstance.cancelled).toBe(1);
  });

  it('disables both buttons while the change is being saved', async () => {
    await renderHost({ pending: true });

    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Save' }).disabled).toBe(true);
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true);
  });
});
