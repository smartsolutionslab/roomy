import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { Button, DescribedByError, FieldError, FormField, Message } from '@roomy/shared-ui';

import { requiredText } from '../required-text';

@Component({
  selector: 'roomy-text-editor',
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
  templateUrl: './text-editor.html',
  styleUrl: './inline-editor.css',
})
export class TextEditor implements OnInit {
  readonly label = input.required<string>();
  readonly requiredMessage = input.required<string>();
  readonly value = input.required<string>();
  readonly pending = input(false);
  readonly errorKey = input<string | null>(null);
  readonly save = output<string>();
  readonly cancelEdit = output();

  protected readonly form = inject(FormBuilder).nonNullable.group({ text: ['', requiredText] });
  protected readonly attempted = signal(false);

  ngOnInit(): void {
    this.form.setValue({ text: this.value() });
  }

  protected submit(): void {
    this.attempted.set(true);
    if (this.form.invalid) return;

    this.save.emit(this.form.getRawValue().text);
  }
}
