import { Component, provideZonelessChangeDetection } from '@angular/core';
import { TranslocoService } from '@jsverse/transloco';
import { MyReservation, officeId, reservationId, roomId } from '@roomy/attendance-api';
import { render, screen, waitFor } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';

import { importAttendanceTestTransloco } from '../../testing/transloco';

import { ReservationItem } from './reservation-item';

const reservation: MyReservation = {
  id: reservationId('res-up'),
  officeId: officeId('o1'),
  officeName: 'Munich',
  roomId: roomId('r1'),
  roomName: 'A1',
  date: '2026-06-10',
};

@Component({
  imports: [ReservationItem],
  template: `<ul class="roomy-list">
    <li class="roomy-list-item">
      <roomy-reservation-item
        [reservation]="reservation"
        [namespace]="namespace"
        [showActions]="showActions"
        [showChange]="showChange"
        [pending]="pending"
        (cancelRequested)="cancelled = cancelled + 1"
        (changeRequested)="changed = changed + 1"
      />
    </li>
  </ul>`,
})
class HostComponent {
  reservation: MyReservation = reservation;
  namespace = 'attendance.mine';
  showActions = true;
  showChange = true;
  pending = false;
  cancelled = 0;
  changed = 0;
}

function renderHost(properties: Partial<HostComponent> = {}) {
  return render(HostComponent, {
    imports: [importAttendanceTestTransloco()],
    providers: [provideZonelessChangeDetection()],
    componentProperties: properties,
  });
}

describe('ReservationItem', () => {
  it('renders the office, room and date', async () => {
    await renderHost({ showActions: false });

    expect(screen.getByText('Munich')).toBeTruthy();
    expect(screen.getByText('A1')).toBeTruthy();
    expect(screen.getByText('Wednesday, June 10, 2026')).toBeTruthy();
  });

  it('shows and announces the date in the active language, also after a switch', async () => {
    const { fixture } = await renderHost();
    expect(
      screen.getByRole('button', {
        name: 'Cancel the reservation for A1 on Wednesday, June 10, 2026',
      }),
    ).toBeTruthy();

    fixture.debugElement.injector.get(TranslocoService).setActiveLang('de');

    expect(await screen.findByText('Mittwoch, 10. Juni 2026')).toBeTruthy();
    expect(
      screen.getByRole('button', {
        name: 'Reservierung für A1 am Mittwoch, 10. Juni 2026 stornieren',
      }),
    ).toBeTruthy();
  });

  const cancelling = {
    action: 'cancel',
    opener: /Cancel the reservation for A1/,
    question: 'Cancel this reservation?',
    confirm: 'Yes, cancel',
    emitted: { cancelled: 1, changed: 0 },
  };
  const changing = {
    action: 'change',
    opener: 'Change',
    question:
      'Changing cancels this reservation now, before you reserve a new place. Do you want to continue?',
    confirm: 'Cancel and reserve again',
    emitted: { cancelled: 0, changed: 1 },
  };

  describe.each([cancelling, changing])('$action', ({ opener, question, confirm, emitted }) => {
    function emittedBy(host: HostComponent) {
      return { cancelled: host.cancelled, changed: host.changed };
    }

    it('asks first, with the focus on the question, and emits once confirmed', async () => {
      const { fixture } = await renderHost();

      await userEvent.click(screen.getByRole('button', { name: opener }));

      const group = screen.getByRole('group', { name: question });
      await waitFor(() => expect(document.activeElement).toBe(group));
      expect(screen.queryByRole('button', { name: opener })).toBeNull();
      expect(emittedBy(fixture.componentInstance)).toEqual({ cancelled: 0, changed: 0 });

      await userEvent.click(screen.getByRole('button', { name: confirm }));

      expect(emittedBy(fixture.componentInstance)).toEqual(emitted);
    });

    it('emits nothing and returns the focus when the reservation is kept', async () => {
      const { fixture } = await renderHost();
      await userEvent.click(screen.getByRole('button', { name: opener }));

      await userEvent.click(screen.getByRole('button', { name: 'Keep reservation' }));

      expect(screen.queryByRole('group')).toBeNull();
      await waitFor(() =>
        expect(document.activeElement).toBe(screen.getByRole('button', { name: opener })),
      );
      expect(emittedBy(fixture.componentInstance)).toEqual({ cancelled: 0, changed: 0 });
    });
  });

  it('disables its actions while a request is pending', async () => {
    await renderHost({ pending: true });

    const buttons = screen.getAllByRole<HTMLButtonElement>('button');
    expect(buttons.map((button) => button.disabled)).toEqual([true, true]);
  });

  it('offers cancel without change when change is disabled', async () => {
    await renderHost({
      namespace: 'attendance.onBehalf',
      showActions: true,
      showChange: false,
    });

    expect(screen.getByRole('button', { name: /Cancel the reservation for A1/ })).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Change' })).toBeNull();
  });

  it('uses the given namespace for its action labels', async () => {
    await renderHost({ namespace: 'attendance.onBehalf', showActions: true });

    expect(screen.getByRole('button', { name: /Cancel the reservation for A1/ })).toBeTruthy();
  });

  it('shows no actions when not actionable', async () => {
    await renderHost({ showActions: false });

    expect(screen.queryByRole('button', { name: /Cancel the reservation for A1/ })).toBeNull();
    expect(screen.queryByRole('button', { name: 'Change' })).toBeNull();
  });
});
