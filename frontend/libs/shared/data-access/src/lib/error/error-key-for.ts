import { HttpErrorResponse } from '@angular/common/http';

import { errorCode } from './error-code';

// `keys` maps error codes to Transloco keys. It may also map an HTTP status, which only counts when the
// response carries no known code.
export function errorKeyFor(
  error: HttpErrorResponse,
  keys: Readonly<Partial<Record<string, string>>>,
  fallback: string,
): string {
  return keys[errorCode(error) ?? ''] ?? keys[error.status] ?? fallback;
}
