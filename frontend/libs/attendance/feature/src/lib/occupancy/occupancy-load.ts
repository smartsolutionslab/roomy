import { HttpErrorResponse } from '@angular/common/http';
import { Signal, computed, effect, inject } from '@angular/core';
import { AttendanceGateway, DateRange, OccupancyDay, OccupancyScope } from '@roomy/attendance-api';
import { errorCode } from '@roomy/shared-data-access';
import { tap } from 'rxjs';

import { BookableOfficesCatalogue } from '../bookable-offices-catalogue';
import { latestLoad } from '../latest-load';

export interface OccupancyLoad {
  readonly days: Signal<OccupancyDay[] | null>;
  readonly loading: Signal<boolean>;
  readonly errorKey: Signal<string | null>;
  // The office or room is gone, so repeating the request cannot help.
  readonly scopeUnknown: Signal<boolean>;
  reload(): void;
}

function isUnknownScope(failure: unknown): boolean {
  if (!(failure instanceof HttpErrorResponse)) return false;

  const code = errorCode(failure);
  return code === 'unknown_office' || code === 'unknown_room';
}

// The occupancy shared by the list and the calendar: loaded whenever the scope or the range changes. An
// unknown scope means the catalogue is out of date, so it is reloaded.
export function occupancyLoad(
  scope: Signal<OccupancyScope | null>,
  range: Signal<DateRange>,
  catalogue: BookableOfficesCatalogue,
): OccupancyLoad {
  const gateway = inject(AttendanceGateway);

  const occupancy = latestLoad((request: DateRange & { scope: OccupancyScope }) =>
    gateway.occupancy(request.scope, request.from, request.to).pipe(
      tap({
        error: (error: unknown) => {
          if (isUnknownScope(error)) catalogue.reload();
        },
      }),
    ),
  );

  effect(() => {
    const chosenScope = scope();
    occupancy.load(chosenScope === null ? null : { scope: chosenScope, ...range() });
  });

  const scopeUnknown = computed(() => isUnknownScope(occupancy.failure()));

  return {
    days: occupancy.value,
    loading: occupancy.loading,
    errorKey: computed(() => {
      if (occupancy.failure() === null) return null;
      return scopeUnknown()
        ? 'attendance.occupancy.unknownScope'
        : 'attendance.occupancy.loadError';
    }),
    scopeUnknown,
    reload: () => occupancy.reload(),
  };
}
