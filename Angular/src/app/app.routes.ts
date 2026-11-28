import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'trips' },
  {
    path: 'trips/new',
    loadComponent: () => import('./features/trips/trip-form/trip-form').then((m) => m.TripForm),
    data: { mode: 'create' },
    title: 'Нова поїздка | Trip Planner',
  },
  {
    path: 'trips/:tripId/edit',
    loadComponent: () => import('./features/trips/trip-form/trip-form').then((m) => m.TripForm),
    data: { mode: 'edit' },
    title: 'Редагування поїздки | Trip Planner',
  },
  {
    path: 'trips/:tripId',
    loadComponent: () =>
      import('./features/trips/trip-details/trip-details').then((m) => m.TripDetails),
    title: 'Деталі поїздки | Trip Planner',
  },
  {
    path: 'trips',
    loadComponent: () => import('./features/trips/trips-page').then((m) => m.TripsPage),
    title: 'Поїздки | Trip Planner',
  },
];
