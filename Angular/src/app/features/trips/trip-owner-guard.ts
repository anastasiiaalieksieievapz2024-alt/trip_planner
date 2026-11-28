import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';
import { authGuard } from '../../core/auth/auth-guard';
import { ApiRequestError } from '../../core/http/api-request-error';
import { parseTripId } from './trip-id';
import { TripsService } from './trips';

export const tripOwnerGuard: CanActivateFn = (route, state) => {
  const tripId = parseTripId(route.paramMap.get('tripId') ?? undefined);
  const router = inject(Router);
  const trips = inject(TripsService);
  const denied = router.createUrlTree(['/access-denied']);
  return authGuard(route, state).pipe(
    switchMap((access) =>
      access === true && tripId !== null
        ? trips.isOwner(tripId).pipe(map((isOwner) => (isOwner ? true : denied)))
        : of(access),
    ),
    catchError((error: unknown) =>
      of(
        error instanceof ApiRequestError && error.kind === 'unauthorized'
          ? router.createUrlTree(['/sign-in'], { queryParams: { returnTo: state.url } })
          : denied,
      ),
    ),
  );
};
