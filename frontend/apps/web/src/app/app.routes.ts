import { Route } from '@angular/router';
import { attendanceRoutes } from '@roomy/attendance-feature';
import { identityRoutes } from '@roomy/identity-feature';
import { organizationRoutes } from '@roomy/organization-feature';
import { notAuthorizedRoute, notFoundRoute } from '@roomy/shared-feature';

export const appRoutes: Route[] = [
  {
    path: '',
    pathMatch: 'full',
    title: 'home.pageTitle',
    loadComponent: () => import('./home/home').then((module) => module.Home),
  },
  notAuthorizedRoute,
  { path: 'identity', children: identityRoutes },
  { path: 'organization', children: organizationRoutes },
  { path: 'attendance', children: attendanceRoutes },
  notFoundRoute,
];
