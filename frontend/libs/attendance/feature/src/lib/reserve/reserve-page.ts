import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import {
  AttendanceGateway,
  BookableOffice,
  BookableRoom,
  EmployeeId,
  OfficeId,
  RoomAvailability,
  RoomId,
  bookableDaysFrom,
  officeId,
} from '@roomy/attendance-api';
import { errorKeyFor, mutation } from '@roomy/shared-data-access';
import { Button, DaySelect, type DayOption, Message, Page, TileGroup } from '@roomy/shared-ui';
import { map } from 'rxjs';

import { bookableOfficesCatalogue } from '../bookable-offices-catalogue';
import { currentDay } from '../current-day';
import { latestLoad } from '../latest-load';
import { localizedDates } from '../localized-dates';
import { officeOptions } from '../office-options';

import { RoomCell } from './room-cell';

const reserveErrorKeys = {
  room_full: 'attendance.reserve.errors.roomFull',
  already_reserved_today: 'attendance.reserve.errors.alreadyReserved',
  not_bookable: 'attendance.reserve.errors.notBookable',
  unknown_room: 'attendance.reserve.errors.unknownRoom',
  concurrency_retry_exhausted: 'attendance.reserve.errors.retry',
};

// The reserve flow: pick an office, then a day, then a room with a remaining place, then confirm. The
// day chooser offers only bookable days, so a past/weekend/out-of-window day cannot be picked, and a
// full room is shown unbookable before submit. `today` is an input defaulting to the Europe/Berlin
// calendar day, so the day rules are deterministic under test.
@Component({
  selector: 'roomy-reserve-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, Page, Message, Button, DaySelect, TileGroup, RoomCell],
  templateUrl: './reserve-page.html',
  styleUrl: './reserve-page.css',
})
export class ReservePage {
  private readonly gateway = inject(AttendanceGateway);
  private readonly dates = localizedDates();

  readonly today = input<string>();
  private readonly currentDay = currentDay(this.today);
  // When set (administrator on-behalf), the reservation is created for that employee; null ⇒ the
  // signed-in caller reserves for themselves.
  readonly onBehalfOf = input<EmployeeId | null>(null);
  // 2 when a page embeds the flow below its own heading; the flow then takes the width of that page.
  readonly headingLevel = input<1 | 2>(1);
  // Emitted after a successful reservation so a host (the on-behalf page) can refresh; ignored by the
  // self-service route.
  readonly reserved = output<void>();

  protected readonly catalogue = bookableOfficesCatalogue();

  protected readonly selectedOfficeId = signal<OfficeId | null>(null);

  protected readonly reserving = mutation();
  private readonly reservedPlace = signal<{ room: string; day: string } | null>(null);
  // Not part of the result message, so that the date follows a language switch.
  protected readonly reservedTexts = computed(() => {
    const place = this.reservedPlace();
    return place === null ? {} : { room: place.room, date: this.dates().day(place.day) };
  });

  protected readonly bookableDays = computed(() => bookableDaysFrom(this.currentDay()));
  // The chosen day, dropped once it is no longer bookable.
  protected readonly selectedDay = linkedSignal<readonly string[], string | null>({
    source: this.bookableDays,
    computation: (days, previous) => days.find((day) => day === previous?.value) ?? null,
  });
  // Each bookable day as a tile: the weekday over the date.
  protected readonly dayOptions = computed<DayOption[]>(() =>
    this.bookableDays().map((day) => ({
      value: day,
      weekday: this.dates().weekday(day),
      date: this.dates().dayAndMonth(day),
    })),
  );
  protected readonly selectedOffice = computed<BookableOffice | null>(
    () => this.catalogue.offices()?.find((office) => office.id === this.selectedOfficeId()) ?? null,
  );
  protected readonly officeOptions = computed(() => officeOptions(this.catalogue.offices() ?? []));

  // Availability is an enhancement; if it fails the rooms still show their capacity and the server
  // remains the authority on a full room at submit time.
  private readonly availability = latestLoad((request: { office: OfficeId; day: string }) =>
    this.gateway
      .occupancyForOffice(request.office, request.day)
      .pipe(map((rooms) => new Map(rooms.map((room) => [room.roomId, room])))),
  );
  // The chosen room, dropped once the availability shows that it is full.
  protected readonly selectedRoomId = linkedSignal<
    ReadonlyMap<RoomId, RoomAvailability> | null,
    RoomId | null
  >({
    source: this.availability.value,
    computation: (availability, previous) => {
      const room = previous?.value ?? null;
      return room !== null && availability?.get(room)?.isFull ? null : room;
    },
  });

  constructor() {
    const office = computed(() => this.selectedOffice()?.id ?? null);
    effect(() => {
      const chosenOffice = office();
      const chosenDay = this.selectedDay();
      this.availability.load(
        chosenOffice === null || chosenDay === null
          ? null
          : { office: chosenOffice, day: chosenDay },
      );
    });
  }

  protected chooseOffice(officeValue: string): void {
    this.selectedOfficeId.set(officeId(officeValue));
    this.selectedRoomId.set(null);
  }

  protected chooseDay(day: string): void {
    this.selectedDay.set(day || null);
    this.selectedRoomId.set(null);
  }

  protected chooseRoom(room: BookableRoom): void {
    this.selectedRoomId.set(room.id);
  }

  protected availabilityFor(room: BookableRoom): RoomAvailability | undefined {
    return this.availability.value()?.get(room.id);
  }

  protected canReserve(): boolean {
    const room = this.selectedRoomId();
    return this.selectedOffice() !== null && this.selectedDay() !== null && room !== null;
  }

  protected reserve(): void {
    const office = this.selectedOffice();
    const room = this.selectedRoomId();
    const day = this.selectedDay();
    if (office === null || room === null || day === null) return;

    const roomName = office.rooms.find((candidate) => candidate.id === room)?.name ?? '';

    this.reserving.run(() => this.gateway.reserve(room, day, this.onBehalfOf() ?? undefined), {
      succeeded: () => {
        this.reservedPlace.set({ room: roomName, day });
        this.selectedRoomId.set(null);
        this.availability.reload();
        this.reserved.emit();
        return { key: 'attendance.reserve.reserved' };
      },
      failed: (error) => {
        const key = errorKeyFor(error, reserveErrorKeys, 'attendance.reserve.errors.generic');
        if (key === reserveErrorKeys.room_full) {
          this.letGoOf(room);
          this.availability.reload();
        }
        if (key === reserveErrorKeys.unknown_room) {
          this.letGoOf(room);
          this.catalogue.reload();
        }
        return key;
      },
    });
  }

  // Another room may have been chosen while the request was running; that choice stays.
  private letGoOf(room: RoomId): void {
    this.selectedRoomId.update((selected) => (selected === room ? null : selected));
  }
}
