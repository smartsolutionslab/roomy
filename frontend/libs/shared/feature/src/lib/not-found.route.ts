import { Route } from '@angular/router';

export const notFoundRoute: Route = {
  path: '**',
  loadComponent: () => import('./not-found/not-found').then((module) => module.NotFound),
};
