import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';

import { SessionService } from './session.service';

const translationFiles = '/i18n/';

export const sessionEndedInterceptor: HttpInterceptorFn = (request, next) => {
  if (request.url.startsWith(translationFiles)) return next(request);

  const session = inject(SessionService);

  return next(request).pipe(
    tap({
      error: (error: HttpErrorResponse) => {
        if (error.status === 401) session.reportUnauthorized();
      },
    }),
  );
};
