import { Component, provideZonelessChangeDetection } from '@angular/core';
import { Room, roomId } from '@roomy/organization-api';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { RoomRow } from './room-row';

const sky: Room = { id: roomId('0199a0b0-0000-7000-8000-000000000020'), name: 'Sky', capacity: 8 };

@Component({
  imports: [RoomRow],
  template: `<ul>
    <li class="offices__room">
      <roomy-room-row
        [room]="room"
        [renaming]="renaming"
        [pending]="pending"
        [errorKey]="errorKey"
        (rename)="renamed = renamed + 1"
        (save)="saved.push($event)"
        (cancelEdit)="cancelled = cancelled + 1"
      />
    </li>
  </ul>`,
})
class HostComponent {
  room: Room = sky;
  renaming = false;
  pending = false;
  errorKey: string | null = null;
  renamed = 0;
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

describe('RoomRow', () => {
  it('shows the room name, capacity and a labelled rename button in the read view', async () => {
    await renderHost({ renaming: false });

    expect(screen.getByText('Sky')).toBeTruthy();
    expect(screen.getByText('8')).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Rename room Sky' })).toBeTruthy();
  });

  it('emits rename when the rename button is clicked', async () => {
    const { fixture } = await renderHost({ renaming: false });

    await userEvent.click(screen.getByRole('button', { name: 'Rename room Sky' }));

    expect(fixture.componentInstance.renamed).toBe(1);
  });

  it('offers no rename while a change is being saved', async () => {
    await renderHost({ pending: true });

    const rename = screen.getByRole<HTMLButtonElement>('button', { name: 'Rename room Sky' });
    expect(rename.disabled).toBe(true);
  });

  it('emits the new name on save and cancel on cancel while renaming', async () => {
    const { fixture } = await renderHost({ renaming: true });

    await userEvent.type(screen.getByLabelText('New room name'), ' Lounge');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(fixture.componentInstance.saved).toEqual(['Sky Lounge']);

    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    expect(fixture.componentInstance.cancelled).toBe(1);
  });

  it('asks for a room name instead of saving an empty one', async () => {
    const { fixture } = await renderHost({ renaming: true });

    await userEvent.clear(screen.getByLabelText('New room name'));
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(screen.getByText('A room name is required.')).toBeTruthy();
    expect(fixture.componentInstance.saved).toEqual([]);
  });

  it('shows why renaming failed', async () => {
    await renderHost({ renaming: true, errorKey: 'organization.rooms.nameConflict' });

    expect(screen.getByText('A room with that name already exists in this office.')).toBeTruthy();
  });
});
