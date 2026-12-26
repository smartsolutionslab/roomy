import { FocusKeyManager } from '@angular/cdk/a11y';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  computed,
  inject,
  input,
  output,
  viewChildren,
} from '@angular/core';

import type { TileOption } from './tile-option';

let uniqueId = 0;

// A single-select control rendered as a group of tiles instead of a dropdown: a radio group whose chosen
// tile is filled with the primary accent. On small screens (smartphones, <=640px) it falls back to a
// native dropdown of the same options. Presentational (type:ui) and controlled — the caller passes the
// already-translated `label`/options and the selected `value`, and receives the chosen option's value.
// `orientation` lays the tiles out in a row (default) or a column; `placeholder` is what the dropdown
// shows while nothing is chosen, and is never emitted.
@Component({
  selector: 'roomy-tile-group',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './tile-group.html',
  styleUrl: './tile-group.css',
})
export class TileGroup {
  readonly label = input.required<string>();
  readonly options = input.required<readonly TileOption[]>();
  readonly value = input<string | null>(null);
  readonly placeholder = input<string | null>(null);
  readonly orientation = input<'horizontal' | 'vertical'>('horizontal');
  readonly selected = output<string>();

  protected readonly labelId = `roomy-tile-group-${uniqueId++}-label`;

  protected readonly chosenIndex = computed(() =>
    this.options().findIndex((option) => option.value === this.value()),
  );
  protected readonly tabStopIndex = computed(() => Math.max(this.chosenIndex(), 0));

  private readonly tiles = viewChildren<string, ElementRef<HTMLElement>>('tile', {
    read: ElementRef,
  });
  private readonly focusableTiles = computed(() =>
    this.tiles().map(({ nativeElement }) => ({ focus: () => nativeElement.focus() })),
  );
  private readonly focusKeys = new FocusKeyManager(this.focusableTiles, inject(Injector))
    .withHorizontalOrientation('ltr')
    .withWrap();

  protected moveChoice(event: KeyboardEvent, focusedIndex: number): void {
    this.focusKeys.updateActiveItem(focusedIndex);
    this.focusKeys.onKeydown(event);

    const index = this.focusKeys.activeItemIndex;
    if (index === null || index === focusedIndex) return;

    this.selected.emit(this.options()[index].value);
  }
}
