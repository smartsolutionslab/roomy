import { Route } from '@angular/router';

export const notFoundRoute: Route = {
  path: '**',
  title: 'shared.notFound.title',
  loadComponent: () => import('./not-found/not-found').then((module) => module.NotFound),
};
