import { Component, provideZonelessChangeDetection } from '@angular/core';
import { BookableRoom, RoomAvailability, roomId } from '@roomy/attendance-api';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importAttendanceTestTransloco } from '../../testing/transloco';

import { RoomCell } from './room-cell';

const room: BookableRoom = { id: roomId('r1'), name: 'A1', capacity: 5 };

@Component({
  imports: [RoomCell],
  template: `<ul class="reserve__rooms">
    <li>
      <roomy-room-cell
        [room]="room"
        [availability]="availability"
        [selected]="selected"
        (chosen)="chosen = chosen + 1"
      />
    </li>
  </ul>`,
})
class HostComponent {
  room: BookableRoom = room;
  availability: RoomAvailability | undefined = undefined;
  selected = false;
  chosen = 0;
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    imports: [importAttendanceTestTransloco()],
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

describe('RoomCell', () => {
  it('shows the room and no availability bar until availability is known', async () => {
    const { container } = await renderHost({ availability: undefined });

    expect(screen.getByText('A1')).toBeTruthy();
    expect(container.querySelector('roomy-usage-bar')).toBeNull();
    expect(screen.getByRole('button', { name: /A1/ }).hasAttribute('aria-disabled')).toBe(false);
  });

  it('shows the free places and a usage bar when not full', async () => {
    const { container } = await renderHost({
      availability: { roomId: room.id, occupied: 1, capacity: 5, isFull: false },
    });

    expect(screen.getByText('4 of 5 free')).toBeTruthy();
    expect(container.querySelector('roomy-usage-bar')).not.toBeNull();
    expect(screen.getByRole('button', { name: /A1/ }).hasAttribute('aria-disabled')).toBe(false);
  });

  it('keeps a full room focusable and announces it as unavailable', async () => {
    await renderHost({
      availability: { roomId: room.id, occupied: 5, capacity: 5, isFull: true },
    });

    await userEvent.tab();

    const tile = screen.getByRole('button', { name: /A1.*Full/ });
    expect(document.activeElement).toBe(tile);
    expect(tile.getAttribute('aria-disabled')).toBe('true');
  });

  it('ignores a click and the keyboard on a full room', async () => {
    const { fixture } = await renderHost({
      availability: { roomId: room.id, occupied: 5, capacity: 5, isFull: true },
    });

    await userEvent.click(screen.getByRole('button', { name: /A1/ }));
    await userEvent.keyboard('{Enter} ');

    expect(fixture.componentInstance.chosen).toBe(0);
  });

  it('reflects the selected state via aria-pressed', async () => {
    await renderHost({ selected: true });

    expect(screen.getByRole('button', { name: /A1/ }).getAttribute('aria-pressed')).toBe('true');
  });

  it('emits chosen when an available room is clicked', async () => {
    const { fixture } = await renderHost({
      availability: { roomId: room.id, occupied: 0, capacity: 5, isFull: false },
    });

    await userEvent.click(screen.getByRole('button', { name: /A1/ }));

    expect(fixture.componentInstance.chosen).toBe(1);
  });
});
