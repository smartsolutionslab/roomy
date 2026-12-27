import { HttpErrorResponse } from '@angular/common/http';

// The request field that a Roomy gateway JSON error body names as refused, or undefined when it names none.
export function errorField(error: HttpErrorResponse): string | undefined {
  return (error.error as { field?: string } | null)?.field;
}
