import { inject } from '@angular/core';
import { ResolveFn } from '@angular/router';
import { catchError, map, of } from 'rxjs';
import { ApiRequestError, ApiRequestErrorKind } from '../../core/http/api-request-error';
import { parseTripId } from './trip-id';
import { TripDetailsDto, TripsService } from './trips';

export type TripDetailsResult =
  | { status: 'loaded'; trip: TripDetailsDto }
  | { status: 'invalid-id' | ApiRequestErrorKind };

export const tripResolver: ResolveFn<TripDetailsResult> = (route) => {
  const tripId = parseTripId(route.paramMap.get('tripId') ?? undefined);
  if (tripId === null) {
    return { status: 'invalid-id' };
  }

  return inject(TripsService)
    .getById(tripId)
    .pipe(
      map((trip): TripDetailsResult => ({ status: 'loaded', trip })),
      catchError((error: unknown) =>
        of<TripDetailsResult>({ status: error instanceof ApiRequestError ? error.kind : 'failed' }),
      ),
    );
};
