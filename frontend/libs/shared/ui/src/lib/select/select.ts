import {
  ChangeDetectionStrategy,
  Component,
  forwardRef,
  input,
  output,
  signal,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

import { DescribedByError } from '../field-error/described-by-error';
import type { FieldError } from '../field-error/field-error';
import { FormField } from '../form-field/form-field';

import type { SelectOption } from './select-option';

// A labelled dropdown built on FormField: a placeholder followed by the given options. The caller passes
// the already-translated label and placeholder plus the {value,label} options. It works two ways: bind a
// reactive form (`formControlName`) to drive and read the selection, or listen to `selected` for the chosen
// value (the empty string when the placeholder is reselected). Use roomy-day-select for a plain list of days.
@Component({
  selector: 'roomy-select',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormField, DescribedByError],
  templateUrl: './select.html',
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => Select), multi: true }],
})
export class Select implements ControlValueAccessor {
  readonly label = input.required<string>();
  readonly placeholder = input.required<string>();
  readonly options = input.required<readonly SelectOption[]>();
  readonly error = input<FieldError | null>(null);
  readonly selected = output<string>();

  protected readonly value = signal('');
  protected readonly disabled = signal(false);

  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  protected choose(value: string): void {
    this.value.set(value);
    this.selected.emit(value);
    this.onChange(value);
  }

  writeValue(value: string | null): void {
    this.value.set(value ?? '');
  }

  registerOnChange(onChange: (value: string) => void): void {
    this.onChange = onChange;
  }

  registerOnTouched(onTouched: () => void): void {
    this.onTouched = onTouched;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected markTouched(): void {
    this.onTouched();
  }
}
