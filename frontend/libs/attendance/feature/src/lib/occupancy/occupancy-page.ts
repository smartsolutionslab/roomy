import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';
import { OccupancyScope, RangePreset, rangeFor } from '@roomy/attendance-api';
import { FormField, Message, type SelectOption, TileGroup, UsageBar } from '@roomy/shared-ui';

import { bookableOfficesCatalogue } from '../bookable-offices-catalogue';
import { currentDay } from '../current-day';
import { localizedDates } from '../localized-dates';

import { occupancyLoad } from './occupancy-load';
import { OccupancyShell } from './occupancy-shell';

const rangeLabelKeys: Record<RangePreset, string> = {
  day: 'attendance.occupancy.presetDay',
  week: 'attendance.occupancy.presetWeek',
  month: 'attendance.occupancy.presetMonth',
};

// The occupancy list: pick an office (optionally a single room) and a day / week / month range, and
// read each day's office rollup + per-room figures. Occupant names render only when the response
// carries them (today/tomorrow); the view is read-only, so a past range simply shows history. `today`
// is an input defaulting to the Europe/Berlin day, so the presets are deterministic under test. The
// office/room selection is owned by roomy-office-room-picker (shared with the calendar).
@Component({
  selector: 'roomy-occupancy-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [TranslocoDirective, FormField, Message, OccupancyShell, TileGroup, UsageBar],
  templateUrl: './occupancy-page.html',
  styleUrl: './occupancy-page.css',
})
export class OccupancyPage {
  readonly today = input<string>();
  private readonly currentDay = currentDay(this.today);

  protected readonly catalogue = bookableOfficesCatalogue();

  protected readonly scope = signal<OccupancyScope | null>(null);
  protected readonly preset = signal<RangePreset>('day');
  // null until the viewer picks a date; the effective anchor falls back to the current day, read lazily so the
  // signal input is bound by the time it is evaluated (a constructor read would see the default).
  protected readonly anchor = signal<string | null>(null);

  protected readonly effectiveAnchor = computed(() => this.anchor() ?? this.currentDay());
  private readonly range = computed(() => rangeFor(this.preset(), this.effectiveAnchor()));

  protected readonly occupancy = occupancyLoad(this.scope, this.range, this.catalogue);

  private readonly dates = localizedDates();
  protected readonly listedDays = computed(
    () =>
      this.occupancy.days()?.map((day) => ({ ...day, heading: this.dates().day(day.date) })) ??
      null,
  );

  protected rangeOptions(translate: (key: string) => string): SelectOption[] {
    return Object.entries(rangeLabelKeys).map(([value, labelKey]) => ({
      value,
      label: translate(labelKey),
    }));
  }

  protected choosePreset(preset: string): void {
    this.preset.set(preset as RangePreset);
  }

  // A cleared date means today. If that is what was shown before, the binding does not change, so the
  // field is filled in here.
  protected changeAnchor(field: HTMLInputElement): void {
    this.anchor.set(field.value || null);
    field.value = this.effectiveAnchor();
  }
}
