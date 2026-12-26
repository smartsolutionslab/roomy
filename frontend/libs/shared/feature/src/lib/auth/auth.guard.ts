import { DOCUMENT } from '@angular/common';
import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';
import { SessionService } from '@roomy/shared-data-access';

import { bffLoginUrl } from './bff-login-url';

// Requires a BFF session for the route. Waits until the session is decided, also through a failed check
// and its retry (the shell offers it), then either allows navigation or sends the browser to the BFF sign-in with a return URL back to the attempted route.
// The redirect is a full-page navigation to the gateway, not an Angular route.
export const authGuard: CanActivateFn = async (_route, state) => {
  const session = inject(SessionService);
  const document = inject(DOCUMENT);

  await session.ensureLoaded();
  if (session.currentUser()) {
    return true;
  }

  document.defaultView?.location.assign(bffLoginUrl(state.url));
  return false;
};
