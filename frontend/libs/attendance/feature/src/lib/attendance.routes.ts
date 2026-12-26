import { Routes } from '@angular/router';
import { adminGuard, authGuard, NavMeta } from '@roomy/shared-feature';

// Attendance is self-service: every route uses authGuard, and only on-behalf adds adminGuard. Reserve
// is the default. Each navigable route carries its presentation in `data.nav`; visibility follows the
// guard it declares.
export const attendanceRoutes: Routes = [
  {
    path: 'reserve',
    title: 'attendance.reserve.title',
    canActivate: [authGuard],
    data: {
      nav: {
        labelKey: 'shell.reserveLink',
        icon: 'reserve',
        order: 10,
        descKey: 'home.cards.reserve',
      } satisfies NavMeta,
    },
    loadComponent: () => import('./reserve/reserve-page').then((module) => module.ReservePage),
  },
  {
    path: 'mine',
    title: 'attendance.mine.title',
    canActivate: [authGuard],
    data: {
      nav: {
        labelKey: 'shell.myReservationsLink',
        icon: 'my-reservations',
        order: 20,
        descKey: 'home.cards.mine',
      } satisfies NavMeta,
    },
    loadComponent: () =>
      import('./my-reservations/my-reservations-page').then((module) => module.MyReservationsPage),
  },
  {
    path: 'occupancy',
    title: 'attendance.occupancy.title',
    canActivate: [authGuard],
    data: {
      nav: {
        labelKey: 'shell.occupancyLink',
        icon: 'occupancy',
        order: 30,
        descKey: 'home.cards.occupancy',
      } satisfies NavMeta,
    },
    loadComponent: () =>
      import('./occupancy/occupancy-page').then((module) => module.OccupancyPage),
  },
  {
    path: 'calendar',
    title: 'attendance.calendar.title',
    canActivate: [authGuard],
    data: {
      nav: {
        labelKey: 'shell.calendarLink',
        icon: 'calendar',
        order: 40,
        descKey: 'home.cards.calendar',
      } satisfies NavMeta,
    },
    loadComponent: () =>
      import('./occupancy/occupancy-calendar').then((module) => module.OccupancyCalendar),
  },
  {
    path: 'on-behalf',
    title: 'attendance.onBehalf.title',
    canActivate: [authGuard, adminGuard],
    data: {
      nav: {
        labelKey: 'shell.onBehalfLink',
        icon: 'on-behalf',
        order: 50,
        descKey: 'home.cards.onBehalf',
      } satisfies NavMeta,
    },
    loadComponent: () => import('./on-behalf/on-behalf-page').then((module) => module.OnBehalfPage),
  },
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'reserve',
  },
];
