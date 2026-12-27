import { Directive, input } from '@angular/core';

import type { FieldError } from './field-error';

@Directive({
  selector: 'input[roomyDescribedByError], select[roomyDescribedByError]',
  host: {
    '[attr.aria-invalid]': "error()?.show() ? 'true' : null",
    '[attr.aria-describedby]': 'error()?.show() ? error()?.id : null',
  },
})
export class DescribedByError {
  readonly error = input.required<FieldError | null>({ alias: 'roomyDescribedByError' });
}
