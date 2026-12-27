import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Button, DescribedByError, FieldError, FormField, Message } from '@roomy/shared-ui';

import { requiredText } from '../required-text';

export interface NewOffice {
  readonly name: string;
  readonly location: string;
}

@Component({
  selector: 'roomy-create-office-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    TranslocoDirective,
    ReactiveFormsModule,
    FormField,
    FieldError,
    DescribedByError,
    Message,
    Button,
  ],
  templateUrl: './create-office-form.html',
})
export class CreateOfficeForm {
  readonly pending = input(false);
  readonly errorKey = input<string | null>(null);
  readonly save = output<NewOffice>();

  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', requiredText],
    location: ['', requiredText],
  });
  protected readonly attempted = signal(false);

  // This form stays on the page after a success, so the page empties it for the next office.
  reset(): void {
    this.form.reset();
    this.attempted.set(false);
  }

  protected submit(): void {
    this.attempted.set(true);
    if (this.form.invalid) return;

    this.save.emit(this.form.getRawValue());
  }
}
