import { HttpErrorResponse } from '@angular/common/http';
import { provideZonelessChangeDetection } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslocoService } from '@jsverse/transloco';
import {
  Office,
  OfficeId,
  OfficesGateway,
  Room,
  RoomId,
  officeId,
  roomId,
} from '@roomy/organization-api';
import { render, screen } from '@testing-library/angular';
import userEvent from '@testing-library/user-event';
import { Observable, Subject, of, throwError } from 'rxjs';

import { importOrganizationTestTransloco } from '../../testing/transloco';

import { OfficesPage } from './offices-page';

const berlin: Office = {
  id: officeId('0199a0b0-0000-7000-8000-000000000010'),
  name: 'Berlin',
  location: 'Berlin, DE',
  capacity: 12,
  rooms: [
    { id: roomId('0199a0b0-0000-7000-8000-000000000020'), name: 'Sky', capacity: 8 },
    { id: roomId('0199a0b0-0000-7000-8000-000000000021'), name: 'Ground', capacity: 4 },
  ],
};

interface GatewayStub {
  list?: () => Observable<Office[]>;
  create?: (name: string, location: string) => Observable<Office>;
  rename?: (office: OfficeId, name: string) => Observable<Office>;
  relocate?: (office: OfficeId, location: string) => Observable<Office>;
  addRoom?: (office: OfficeId, name: string, capacity: number) => Observable<Room>;
  renameRoom?: (office: OfficeId, room: RoomId, name: string) => Observable<Office>;
}

function renderPage(offices: Office[], stub: GatewayStub = {}) {
  const gateway = {
    listOffices: stub.list ?? (() => of(offices)),
    createOffice:
      stub.create ??
      ((name: string, location: string) =>
        of<Office>({ id: officeId('created'), name, location, capacity: 0, rooms: [] })),
    renameOffice:
      stub.rename ?? ((_office: OfficeId, name: string) => of<Office>({ ...berlin, name })),
    relocateOffice:
      stub.relocate ??
      ((_office: OfficeId, location: string) => of<Office>({ ...berlin, location })),
    addRoom:
      stub.addRoom ??
      ((_office: OfficeId, name: string, capacity: number) =>
        of<Room>({ id: roomId('created-room'), name, capacity })),
    renameRoom: stub.renameRoom ?? (() => of<Office>(berlin)),
  };

  return render(OfficesPage, {
    imports: [importOrganizationTestTransloco()],
    providers: [provideZonelessChangeDetection(), { provide: OfficesGateway, useValue: gateway }],
  });
}

function rejectedAs(code: string | undefined): Observable<never> {
  const error = code === undefined ? null : { code, message: 'Raw backend text.' };
  return throwError(() => new HttpErrorResponse({ status: 409, error }));
}

const concurrentChange =
  'Someone else changed this at the same time. Please reload the page or try again.';
const officeNameTaken = 'An office with that name already exists.';
const roomNameTaken = 'A room with that name already exists in this office.';
const changeNotSaved = 'We could not save the change. Please try again.';

interface RejectableAction {
  action: string;
  reject: (code: string | undefined) => GatewayStub;
  submit: () => Promise<void>;
  typedInto: string;
  generalError: string;
}

const createOffice: RejectableAction = {
  action: 'creating an office',
  reject: (code) => ({ create: () => rejectedAs(code) }),
  submit: async () => {
    await userEvent.type(screen.getByLabelText('Name'), 'Typed');
    await userEvent.type(screen.getByLabelText('Location'), 'Munich, DE');
    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));
  },
  typedInto: 'Name',
  generalError: 'We could not create the office. Please try again.',
};

const renameOffice: RejectableAction = {
  action: 'renaming an office',
  reject: (code) => ({ rename: () => rejectedAs(code) }),
  submit: () => saveInEditor('Rename', 'New name'),
  typedInto: 'New name',
  generalError: changeNotSaved,
};

const relocateOffice: RejectableAction = {
  action: 'relocating an office',
  reject: (code) => ({ relocate: () => rejectedAs(code) }),
  submit: () => saveInEditor('Change location', 'New location'),
  typedInto: 'New location',
  generalError: changeNotSaved,
};

const addRoom: RejectableAction = {
  action: 'adding a room',
  reject: (code) => ({ addRoom: () => rejectedAs(code) }),
  submit: async () => {
    await userEvent.click(screen.getByRole('button', { name: 'Add room' }));
    await userEvent.type(screen.getByLabelText('Room name'), 'Typed');
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));
  },
  typedInto: 'Room name',
  generalError: 'We could not save the room. Please try again.',
};

const renameRoom: RejectableAction = {
  action: 'renaming a room',
  reject: (code) => ({ renameRoom: () => rejectedAs(code) }),
  submit: () => saveInEditor('Rename room Sky', 'New room name'),
  typedInto: 'New room name',
  generalError: changeNotSaved,
};

const rejectableActions = [createOffice, renameOffice, relocateOffice, addRoom, renameRoom];

async function saveInEditor(openButton: string, field: string): Promise<void> {
  await userEvent.click(screen.getByRole('button', { name: openButton }));
  await userEvent.clear(screen.getByLabelText(field));
  await userEvent.type(screen.getByLabelText(field), 'Typed');
  await userEvent.click(screen.getByRole('button', { name: 'Save' }));
}

function alertTexts(): (string | undefined)[] {
  return screen.queryAllByRole('alert').map((alert) => alert.textContent?.trim());
}

describe('OfficesPage', () => {
  it('lists each office with its location, derived capacity and rooms', async () => {
    await renderPage([berlin]);

    expect(await screen.findByRole('heading', { name: 'Berlin' })).toBeTruthy();
    expect(screen.getByText('Berlin, DE')).toBeTruthy();
    expect(screen.getByText('Sky')).toBeTruthy();
    expect(screen.getByText('Ground')).toBeTruthy();
    expect(screen.getByText('12')).toBeTruthy();
  });

  it('shows an empty state when there are no offices', async () => {
    await renderPage([]);

    expect(await screen.findByText('No offices yet.')).toBeTruthy();
  });

  it('announces an error when the offices cannot be loaded', async () => {
    await renderPage([], { list: () => throwError(() => new Error('boom')) });

    expect(await screen.findByText('We could not load the offices.')).toBeTruthy();
  });

  it('creates an office, shows it in the list and announces the result', async () => {
    const munich: Office = {
      id: officeId('0199a0b0-0000-7000-8000-000000000030'),
      name: 'Munich',
      location: 'Munich, DE',
      capacity: 0,
      rooms: [],
    };
    await renderPage([berlin], { create: () => of(munich) });

    await userEvent.type(screen.getByLabelText('Name'), 'Munich');
    await userEvent.type(screen.getByLabelText('Location'), 'Munich, DE');
    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));

    expect(await screen.findByRole('heading', { name: 'Munich' })).toBeTruthy();
    expect(await screen.findByText('Office Munich created.')).toBeTruthy();
  });

  it('shows a field-level conflict and adds nothing when the name is taken', async () => {
    await renderPage([berlin], { create: () => rejectedAs('office.name_taken') });

    await userEvent.type(screen.getByLabelText('Name'), 'Berlin');
    await userEvent.type(screen.getByLabelText('Location'), 'Berlin, DE');
    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));

    expect(await screen.findByText('An office with that name already exists.')).toBeTruthy();
    expect(screen.getAllByRole('heading', { name: 'Berlin' })).toHaveLength(1);
  });

  it('announces a non-blocking error when creating fails', async () => {
    await renderPage([berlin], { create: () => throwError(() => ({ status: 500 })) });

    await userEvent.type(screen.getByLabelText('Name'), 'Munich');
    await userEvent.type(screen.getByLabelText('Location'), 'Munich, DE');
    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));

    expect(
      await screen.findByText('We could not create the office. Please try again.'),
    ).toBeTruthy();
  });

  // US3 — edit office (rename + relocate)

  it('renames an office and reflects the new name with an announced result', async () => {
    await renderPage([berlin], { rename: (_office, name) => of({ ...berlin, name }) });

    await userEvent.click(screen.getByRole('button', { name: 'Rename' }));
    const input = screen.getByLabelText('New name');
    await userEvent.clear(input);
    await userEvent.type(input, 'Berlin HQ');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByRole('heading', { name: 'Berlin HQ' })).toBeTruthy();
    expect(await screen.findByText('Office Berlin HQ updated.')).toBeTruthy();
  });

  it('shows a field-level conflict when renaming to a taken name', async () => {
    await renderPage([berlin], { rename: () => rejectedAs('office.name_taken') });

    await userEvent.click(screen.getByRole('button', { name: 'Rename' }));
    await userEvent.clear(screen.getByLabelText('New name'));
    await userEvent.type(screen.getByLabelText('New name'), 'Munich');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByText('An office with that name already exists.')).toBeTruthy();

    // The editor stays open so the name can be fixed; the office itself is unchanged.
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    expect(screen.getByRole('heading', { name: 'Berlin' })).toBeTruthy();
    expect(screen.queryByRole('heading', { name: 'Munich' })).toBeNull();
  });

  it('changes an office location', async () => {
    await renderPage([berlin], { relocate: (_office, location) => of({ ...berlin, location }) });

    await userEvent.click(screen.getByRole('button', { name: 'Change location' }));
    const input = screen.getByLabelText('New location');
    await userEvent.clear(input);
    await userEvent.type(input, 'Berlin, Mitte');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByText('Berlin, Mitte')).toBeTruthy();
  });

  it('tells the admin when the office no longer exists', async () => {
    await renderPage([berlin], { rename: () => throwError(() => ({ status: 404 })) });

    await userEvent.click(screen.getByRole('button', { name: 'Rename' }));
    await userEvent.clear(screen.getByLabelText('New name'));
    await userEvent.type(screen.getByLabelText('New name'), 'Berlin HQ');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByText('That office no longer exists.')).toBeTruthy();
  });

  // US4 — rooms (add + rename)

  it('adds a room and grows the office capacity, announcing the result', async () => {
    await renderPage([berlin], {
      addRoom: (_office, name, capacity) => of<Room>({ id: roomId('room-3'), name, capacity }),
    });

    await userEvent.click(screen.getByRole('button', { name: 'Add room' }));
    await userEvent.type(screen.getByLabelText('Room name'), 'Lab');
    const capacity = screen.getByLabelText('Capacity (places)');
    await userEvent.clear(capacity);
    await userEvent.type(capacity, '6');
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));

    expect(await screen.findByText('Lab')).toBeTruthy();
    expect(await screen.findByText('Room Lab added.')).toBeTruthy();
    expect(screen.getByText('18')).toBeTruthy();
  });

  it('rejects a room with capacity below 1 without calling the gateway', async () => {
    const addRoom = vi.fn();
    await renderPage([berlin], { addRoom });

    await userEvent.click(screen.getByRole('button', { name: 'Add room' }));
    await userEvent.type(screen.getByLabelText('Room name'), 'Lab');
    const capacity = screen.getByLabelText('Capacity (places)');
    await userEvent.clear(capacity);
    await userEvent.type(capacity, '0');
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));

    expect(await screen.findByText('Capacity must be at least 1.')).toBeTruthy();
    expect(addRoom).not.toHaveBeenCalled();
  });

  it('rejects a blank room name without calling the gateway', async () => {
    const addRoom = vi.fn();
    await renderPage([berlin], { addRoom });

    await userEvent.click(screen.getByRole('button', { name: 'Add room' }));
    const capacity = screen.getByLabelText('Capacity (places)');
    await userEvent.clear(capacity);
    await userEvent.type(capacity, '4');
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));

    expect(await screen.findByText('A room name is required.')).toBeTruthy();
    expect(addRoom).not.toHaveBeenCalled();
  });

  it('shows a field-level conflict when a room name is taken', async () => {
    await renderPage([berlin], { addRoom: () => rejectedAs('office.room_name_taken') });

    await userEvent.click(screen.getByRole('button', { name: 'Add room' }));
    await userEvent.type(screen.getByLabelText('Room name'), 'Sky');
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));

    expect(
      await screen.findByText('A room with that name already exists in this office.'),
    ).toBeTruthy();
  });

  it('renames a room and reflects the new name', async () => {
    await renderPage([berlin], {
      renameRoom: (_office, room, name) =>
        of<Office>({
          ...berlin,
          rooms: berlin.rooms.map((r) => (r.id === room ? { ...r, name } : r)),
        }),
    });

    await userEvent.click(screen.getByRole('button', { name: 'Rename room Sky' }));
    const input = screen.getByLabelText('New room name');
    await userEvent.clear(input);
    await userEvent.type(input, 'Sky Lounge');
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByText('Sky Lounge')).toBeTruthy();
    expect(await screen.findByText('Room Sky Lounge renamed.')).toBeTruthy();
  });

  it('keeps only one inline editor open at a time across offices', async () => {
    const munich: Office = {
      id: officeId('0199a0b0-0000-7000-8000-000000000030'),
      name: 'Munich',
      location: 'Munich, DE',
      capacity: 0,
      rooms: [],
    };
    await renderPage([berlin, munich]);

    // Open the first office's rename editor; its own Rename button is then replaced by the form,
    // so the one Rename button left belongs to the second office.
    await userEvent.click((await screen.findAllByRole('button', { name: 'Rename' }))[0]);
    expect(screen.getAllByLabelText('New name')).toHaveLength(1);

    await userEvent.click(screen.getByRole('button', { name: 'Rename' }));

    // The first editor closed when the second opened — still exactly one editor on the page.
    expect(screen.getAllByLabelText('New name')).toHaveLength(1);
  });

  // Why a change was rejected with a 409

  it.each(rejectableActions)(
    'says that someone else made a change at the same time when $action overlaps',
    async ({ reject, submit, typedInto }) => {
      await renderPage([berlin], reject('concurrent_change'));

      await submit();

      expect(alertTexts()).toEqual([concurrentChange]);
      expect(screen.getByLabelText<HTMLInputElement>(typedInto).value).toBe('Typed');
      expect(screen.getAllByRole('listitem')).toHaveLength(3);
    },
  );

  it.each([
    { ...createOffice, code: 'office.name_taken', nameTaken: officeNameTaken },
    { ...renameOffice, code: 'office.name_taken', nameTaken: officeNameTaken },
    { ...addRoom, code: 'office.room_name_taken', nameTaken: roomNameTaken },
    { ...renameRoom, code: 'office.room_name_taken', nameTaken: roomNameTaken },
  ])(
    'says only that the name is taken when $action hits a taken name',
    async ({ reject, submit, code, nameTaken }) => {
      await renderPage([berlin], reject(code));

      await submit();

      expect(alertTexts()).toEqual([nameTaken]);
    },
  );

  it.each(
    rejectableActions.flatMap((rejectable) => [
      { ...rejectable, code: 'office.something_new' },
      { ...rejectable, code: undefined },
    ]),
  )(
    'shows the general error when $action is rejected with the 409 code $code',
    async ({ reject, submit, code, generalError }) => {
      await renderPage([berlin], reject(code));

      await submit();

      expect(alertTexts()).toEqual([generalError]);
    },
  );

  it('explains an overlapping change in German', async () => {
    await renderPage([berlin], renameOffice.reject('concurrent_change'));
    await renameOffice.submit();

    TestBed.inject(TranslocoService).setActiveLang('de');

    expect(
      await screen.findByText(
        'Jemand anderes hat dies gleichzeitig geändert. Bitte die Seite neu laden oder erneut versuchen.',
      ),
    ).toBeTruthy();
  });

  it('removes the message about an overlapping change when repeating the rename succeeds', async () => {
    const rename = vi
      .fn()
      .mockReturnValueOnce(rejectedAs('concurrent_change'))
      .mockReturnValueOnce(of({ ...berlin, name: 'Typed' }));
    await renderPage([berlin], { rename });
    await renameOffice.submit();
    expect(alertTexts()).toEqual([concurrentChange]);

    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(await screen.findByRole('heading', { name: 'Typed' })).toBeTruthy();
    expect(alertTexts()).toEqual([]);
  });

  it('removes the message about an overlapping change when repeating the creation succeeds', async () => {
    const create = vi
      .fn()
      .mockReturnValueOnce(rejectedAs('concurrent_change'))
      .mockReturnValueOnce(of({ ...berlin, id: officeId('created'), name: 'Typed' }));
    await renderPage([berlin], { create });
    await createOffice.submit();
    expect(alertTexts()).toEqual([concurrentChange]);

    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));

    expect(await screen.findByRole('heading', { name: 'Typed' })).toBeTruthy();
    expect(alertTexts()).toEqual([]);
  });

  // Saving without a value

  it.each([
    { open: 'Rename', field: 'New name', message: 'An office name is required.' },
    { open: 'Change location', field: 'New location', message: 'A location is required.' },
    { open: 'Rename room Sky', field: 'New room name', message: 'A room name is required.' },
  ])('asks for a value instead of saving an empty "$field"', async ({ open, field, message }) => {
    const save = vi.fn();
    await renderPage([berlin], { rename: save, relocate: save, renameRoom: save });

    await userEvent.click(screen.getByRole('button', { name: open }));
    await userEvent.clear(screen.getByLabelText(field));
    await userEvent.click(screen.getByRole('button', { name: 'Save' }));

    expect(alertTexts()).toEqual([message]);
    expect(save).not.toHaveBeenCalled();
  });

  it('asks for the name and location instead of creating an empty office', async () => {
    const create = vi.fn();
    await renderPage([berlin], { create });

    await userEvent.click(screen.getByRole('button', { name: 'Create office' }));

    expect(alertTexts()).toEqual(['An office name is required.', 'A location is required.']);
    expect(create).not.toHaveBeenCalled();
  });

  it('starts an editor with the current value and without old errors', async () => {
    await renderPage([berlin], renameOffice.reject('office.name_taken'));
    await renameOffice.submit();
    expect(alertTexts()).toEqual([officeNameTaken]);

    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    expect(alertTexts()).toEqual([]);
    await userEvent.click(screen.getByRole('button', { name: 'Rename' }));

    expect(screen.getByLabelText<HTMLInputElement>('New name').value).toBe('Berlin');
    expect(alertTexts()).toEqual([]);
  });

  // One request at a time

  it('creates an office once when it is submitted again before the answer', async () => {
    const answer = new Subject<Office>();
    const create = vi.fn(() => answer);
    await renderPage([berlin], { create });

    await createOffice.submit();
    const submit = screen.getByRole<HTMLButtonElement>('button', { name: 'Create office' });
    expect(submit.disabled).toBe(true);
    await userEvent.click(submit);
    await userEvent.type(screen.getByLabelText('Name'), '{Enter}');
    submit.form?.dispatchEvent(new Event('submit'));
    expect(create).toHaveBeenCalledTimes(1);

    answer.next({ ...berlin, id: officeId('created'), name: 'Munich' });

    expect(await screen.findByText('Office Munich created.')).toBeTruthy();
    expect(submit.disabled).toBe(false);
    expect(screen.getByLabelText<HTMLInputElement>('Name').value).toBe('');
  });

  it('adds a room once and keeps the editor until the answer', async () => {
    const answer = new Subject<Room>();
    const add = vi.fn(() => answer);
    await renderPage([berlin], { addRoom: add });

    await addRoom.submit();
    await userEvent.click(screen.getByRole('button', { name: 'Add' }));
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));
    await userEvent.click(screen.getByRole('button', { name: 'Rename' }));
    expect(add).toHaveBeenCalledTimes(1);
    expect(screen.getByLabelText('Room name')).toBeTruthy();
    expect(screen.queryByLabelText('New name')).toBeNull();

    answer.next({ id: roomId('created-room'), name: 'Lab', capacity: 1 });

    expect(await screen.findByText('Room Lab added.')).toBeTruthy();
    expect(screen.queryByLabelText('Room name')).toBeNull();
  });

  it('removes the last result when the next action starts', async () => {
    await renderPage([berlin], { rename: () => new Subject<Office>() });
    await createOffice.submit();
    expect(screen.getByText('Office Typed created.')).toBeTruthy();

    await userEvent.click(screen.getAllByRole('button', { name: 'Rename' })[1]);

    expect(screen.queryByText('Office Typed created.')).toBeNull();
  });

  it.each(['office.not_found', 'office.room_not_found'])(
    'closes the editor and loads the offices again when the answer is %s',
    async (code) => {
      const list = vi.fn(() => of([berlin]));
      await renderPage([berlin], { list, ...renameRoom.reject(code) });

      await renameRoom.submit();

      expect(alertTexts()).toEqual(['That office no longer exists.']);
      expect(screen.queryByLabelText('New room name')).toBeNull();
      expect(list).toHaveBeenCalledTimes(2);
    },
  );
});
