import { HttpErrorResponse } from '@angular/common/http';

export function errorCode(error: HttpErrorResponse): string | undefined {
  return (error.error as { code?: string } | null)?.code;
}
