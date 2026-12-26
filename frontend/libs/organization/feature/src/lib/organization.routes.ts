import { Routes } from '@angular/router';
import { adminGuard, authGuard, NavMeta } from '@roomy/shared-feature';

export const organizationRoutes: Routes = [
  {
    path: 'offices',
    title: 'organization.offices.title',
    canActivate: [authGuard, adminGuard],
    data: {
      nav: {
        labelKey: 'shell.officesLink',
        icon: 'offices',
        order: 60,
        descKey: 'home.cards.offices',
      } satisfies NavMeta,
    },
    loadComponent: () => import('./offices/offices-page').then((module) => module.OfficesPage),
  },
  {
    path: 'employees/directory',
    title: 'organization.directory.title',
    canActivate: [authGuard, adminGuard],
    data: {
      nav: {
        labelKey: 'shell.employeesLink',
        icon: 'employees',
        order: 62,
        descKey: 'home.cards.employees',
      } satisfies NavMeta,
    },
    loadComponent: () =>
      import('./directory/employee-directory-page').then((module) => module.EmployeeDirectoryPage),
  },
  {
    path: 'employees/hire',
    title: 'organization.hire.title',
    canActivate: [authGuard, adminGuard],
    data: {
      nav: {
        labelKey: 'shell.hireLink',
        icon: 'hire',
        order: 65,
        descKey: 'home.cards.hire',
      } satisfies NavMeta,
    },
    loadComponent: () =>
      import('./hire/hire-employee-page').then((module) => module.HireEmployeePage),
  },
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'offices',
  },
];
