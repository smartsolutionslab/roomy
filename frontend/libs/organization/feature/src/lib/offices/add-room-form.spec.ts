import { Component, provideZonelessChangeDetection } from '@angular/core';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { AddRoomForm, NewRoom } from './add-room-form';

@Component({
  imports: [AddRoomForm],
  template: `<roomy-add-room-form
    [pending]="pending"
    [errorKey]="errorKey"
    (save)="saved.push($event)"
    (cancelEdit)="cancelled = cancelled + 1"
  />`,
})
class HostComponent {
  pending = false;
  errorKey: string | null = null;
  saved: NewRoom[] = [];
  cancelled = 0;
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    imports: [importOrganizationTestTransloco()],
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

describe('AddRoomForm', () => {
  it('emits the new room', async () => {
    const { fixture } = await renderHost();

    await userEvent.type(screen.getByLabelText('Room name'), 'Lab');
    const capacity = screen.getByLabelText('Capacity (places)');
    await userEvent.clear(capacity);
    await userEvent.type(capacity, '6');
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));

    expect(fixture.componentInstance.saved).toEqual([{ name: 'Lab', capacity: 6 }]);
  });

  it('asks for a name and a capacity instead of saving', async () => {
    const { fixture } = await renderHost();
    await userEvent.type(screen.getByLabelText('Room name'), '  ');
    await userEvent.clear(screen.getByLabelText('Capacity (places)'));

    await userEvent.click(screen.getByRole('button', { name: 'Add' }));

    expect(
      screen.getByRole('textbox', { name: 'Room name', description: 'A room name is required.' }),
    ).toBeTruthy();
    expect(
      screen.getByRole('spinbutton', {
        name: 'Capacity (places)',
        description: 'Capacity must be at least 1.',
      }),
    ).toBeTruthy();
    expect(fixture.componentInstance.saved).toEqual([]);
  });

  it('shows why adding the room failed', async () => {
    await renderHost({ errorKey: 'organization.rooms.nameConflict' });

    expect(screen.getByText('A room with that name already exists in this office.')).toBeTruthy();
  });

  it('emits a cancel', async () => {
    const { fixture } = await renderHost();

    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));

    expect(fixture.componentInstance.cancelled).toBe(1);
  });

  it('disables both buttons while the room is being saved', async () => {
    await renderHost({ pending: true });

    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Add' }).disabled).toBe(true);
    expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Cancel' }).disabled).toBe(true);
  });
});
