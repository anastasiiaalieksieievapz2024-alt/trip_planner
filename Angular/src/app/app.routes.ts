import { Routes } from '@angular/router';
import { authGuard, requireTripPermissions } from './core/auth/auth-guard';
import { tripOwnerGuard } from './features/trips/trip-owner-guard';
import { tripResolver } from './features/trips/trip-resolver';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'home' },
  {
    path: 'home',
    canActivate: [authGuard],
    loadComponent: () => import('./features/home/home-page').then((m) => m.HomePage),
    title: 'Головна | Trip Planner',
  },
  {
    path: 'sign-in',
    loadComponent: () => import('./core/auth/access-page').then((m) => m.AccessPage),
    data: { mode: 'sign-in' },
    title: 'Вхід | Trip Planner',
  },
  {
    path: 'access-denied',
    loadComponent: () => import('./core/auth/access-page').then((m) => m.AccessPage),
    data: { mode: 'denied' },
    title: 'Доступ обмежено | Trip Planner',
  },
  {
    path: 'trips/new',
    canActivate: [requireTripPermissions('read:trips', 'create:trips', 'read:routes')],
    loadComponent: () => import('./features/trips/trip-form/trip-form').then((m) => m.TripForm),
    data: { mode: 'create' },
    title: 'Нова поїздка | Trip Planner',
  },
  {
    path: 'trips/:tripId/edit',
    canActivate: [tripOwnerGuard],
    resolve: { result: tripResolver },
    loadComponent: () => import('./features/trips/trip-form/trip-form').then((m) => m.TripForm),
    data: { mode: 'edit' },
    title: 'Редагування поїздки | Trip Planner',
  },
  {
    path: 'trips/:tripId',
    canActivate: [authGuard],
    resolve: { result: tripResolver },
    loadComponent: () =>
      import('./features/trips/trip-details/trip-details').then((m) => m.TripDetails),
    title: 'Деталі поїздки | Trip Planner',
  },
  {
    path: 'trips',
    canActivate: [authGuard],
    loadComponent: () => import('./features/trips/trips-page').then((m) => m.TripsPage),
    title: 'Поїздки | Trip Planner',
  },
  {
    path: 'routes',
    canActivate: [requireTripPermissions('read:routes')],
    loadComponent: () => import('./features/routes/routes-page').then((m) => m.RoutesPage),
    title: 'Маршрути | Trip Planner',
  },
  {
    path: 'routes/:routeId',
    canActivate: [requireTripPermissions('read:routes')],
    loadComponent: () => import('./features/routes/routes-page').then((m) => m.RoutesPage),
    title: 'Деталі маршруту | Trip Planner',
  },
  {
    path: '**',
    loadComponent: () => import('./core/auth/access-page').then((m) => m.AccessPage),
    data: { mode: 'not-found' },
    title: 'Сторінку не знайдено | Trip Planner',
  },
];
