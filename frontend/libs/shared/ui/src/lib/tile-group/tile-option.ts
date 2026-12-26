import type { SelectOption } from '../select/select-option';

// An option shown as a tile, with an optional second line under the label (used by the day picker).
export interface TileOption extends SelectOption {
  readonly detail?: string;
}
