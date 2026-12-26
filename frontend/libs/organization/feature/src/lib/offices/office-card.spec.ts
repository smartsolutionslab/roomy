import { Component, provideZonelessChangeDetection } from '@angular/core';
import { Office, Room, officeId, roomId } from '@roomy/organization-api';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { NewRoom } from './add-room-form';
import { ActiveEditor, OfficeCard, RoomRename } from './office-card';

const sky: Room = { id: roomId('0199a0b0-0000-7000-8000-000000000020'), name: 'Sky', capacity: 8 };
const ground: Room = {
  id: roomId('0199a0b0-0000-7000-8000-000000000021'),
  name: 'Ground',
  capacity: 4,
};
const berlin: Office = {
  id: officeId('0199a0b0-0000-7000-8000-000000000010'),
  name: 'Berlin',
  location: 'Berlin, DE',
  capacity: 12,
  rooms: [sky, ground],
};

@Component({
  imports: [OfficeCard],
  template: `<ul class="roomy-list">
    <li roomyCard>
      <roomy-office-card
        [office]="office"
        [editor]="editor"
        [pending]="pending"
        [errorKey]="errorKey"
        (editOpen)="opened.push($event)"
        (officeRename)="renamed.push($event)"
        (officeRelocate)="relocated.push($event)"
        (roomAdd)="added.push($event)"
        (roomRename)="roomsRenamed.push($event)"
        (editCancel)="cancelled = cancelled + 1"
      />
    </li>
  </ul>`,
})
class HostComponent {
  office: Office = berlin;
  editor: ActiveEditor | null = null;
  pending = false;
  errorKey: string | null = null;
  opened: ActiveEditor[] = [];
  renamed: string[] = [];
  relocated: string[] = [];
  added: NewRoom[] = [];
  roomsRenamed: RoomRename[] = [];
  cancelled = 0;
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    imports: [importOrganizationTestTransloco()],
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

describe('OfficeCard', () => {
  it('renders the office name, location, derived capacity and its rooms', async () => {
    await renderHost();

    expect(screen.getByRole('heading', { name: 'Berlin' })).toBeTruthy();
    expect(screen.getByText('Berlin, DE')).toBeTruthy();
    expect(screen.getByText('12')).toBeTruthy();
    expect(screen.getByText('Sky')).toBeTruthy();
    expect(screen.getByText('Ground')).toBeTruthy();
  });

  it('emits which editor to open', async () => {
    const { fixture } = await renderHost();

    await userEvent.click(screen.getByRole('button', { name: 'Rename' }));
    await userEvent.click(screen.getByRole('button', { name: 'Change location' }));
    await userEvent.click(screen.getByRole('button', { name: 'Add room' }));
    await userEvent.click(screen.getByRole('button', { name: 'Rename room Sky' }));

    expect(fixture.componentInstance.opened).toEqual([
      { kind: 'rename-office', officeId: berlin.id },
      { kind: 'relocate-office', officeId: berlin.id },
      { kind: 'add-room', officeId: berlin.id },
      { kind: 'rename-room', officeId: berlin.id, roomId: sky.id },
    ]);
  });

  it('opens no editor while a change is being saved', async () => {
    await renderHost({ pending: true });

    const openers = screen.getAllByRole<HTMLButtonElement>('button');
    expect(openers).toHaveLength(5);
    expect(openers.every((opener) => opener.disabled)).toBe(true);
  });

  it('starts the rename editor with the name and emits the new one, or a cancel', async () => {
    const { fixture } = await renderHost({
      editor: { kind: 'rename-office', officeId: berlin.id },
    });

    await userEvent.type(screen.getByLabelText('New name'), ' HQ');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));
    expect(fixture.componentInstance.renamed).toEqual(['Berlin HQ']);

    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    expect(fixture.componentInstance.cancelled).toBe(1);
  });

  it('starts the location editor with the location and emits the new one', async () => {
    const { fixture } = await renderHost({
      editor: { kind: 'relocate-office', officeId: berlin.id },
    });

    await userEvent.type(screen.getByLabelText('New location'), ', Mitte');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(fixture.componentInstance.relocated).toEqual(['Berlin, DE, Mitte']);
  });

  it('emits the new room from the add-room editor', async () => {
    const { fixture } = await renderHost({ editor: { kind: 'add-room', officeId: berlin.id } });

    await userEvent.type(screen.getByLabelText('Room name'), 'Lab');
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));

    expect(fixture.componentInstance.added).toEqual([{ name: 'Lab', capacity: 1 }]);
  });

  it('emits the room with its new name from the room editor', async () => {
    const { fixture } = await renderHost({
      editor: { kind: 'rename-room', officeId: berlin.id, roomId: sky.id },
    });

    await userEvent.type(screen.getByLabelText('New room name'), ' Lounge');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(fixture.componentInstance.roomsRenamed).toEqual([
      { roomId: sky.id, name: 'Sky Lounge' },
    ]);
  });

  it('shows the error in the open editor only', async () => {
    await renderHost({
      editor: { kind: 'rename-room', officeId: berlin.id, roomId: sky.id },
      errorKey: 'organization.edit.error',
    });

    expect(screen.getAllByRole('alert')).toHaveLength(1);
  });
});
