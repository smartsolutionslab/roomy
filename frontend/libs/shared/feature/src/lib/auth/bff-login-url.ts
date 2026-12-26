import { computed, inject, Signal } from '@angular/core';
import { Router } from '@angular/router';

export function bffLoginUrl(returnUrl: string): string {
  return `/bff/login?returnUrl=${encodeURIComponent(returnUrl)}`;
}

// The sign-in link of the page the visitor is on; it follows every navigation.
export function currentPageLoginUrl(): Signal<string> {
  const { lastSuccessfulNavigation } = inject(Router);

  return computed(() => bffLoginUrl(lastSuccessfulNavigation()?.finalUrl?.toString() ?? '/'));
}
