import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Button, DescribedByError, FieldError, FormField, Message } from '@roomy/shared-ui';

import { requiredText } from '../required-text';

export interface NewRoom {
  readonly name: string;
  readonly capacity: number;
}

@Component({
  selector: 'roomy-add-room-form',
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
  templateUrl: './add-room-form.html',
  styleUrl: './inline-editor.css',
})
export class AddRoomForm {
  readonly pending = input(false);
  readonly errorKey = input<string | null>(null);
  readonly save = output<NewRoom>();
  readonly cancelEdit = output();

  protected readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', requiredText],
    capacity: [1, [Validators.required, Validators.min(1)]],
  });
  protected readonly attempted = signal(false);

  protected submit(): void {
    this.attempted.set(true);
    if (this.form.invalid) return;

    this.save.emit(this.form.getRawValue());
  }
}
