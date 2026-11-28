import { inject, Service } from '@angular/core';
import { map, of, switchMap } from 'rxjs';
import { ApiClient } from '../../core/http/api-client';

export interface TripDetailsDto {
  tripId: number;
  tripName: string;
  destination: string;
  startDate: string;
  endDate: string;
  description: string | null;
}

interface PlannerAccount {
  plannerUserId: number | null;
}

interface TripMember {
  userId: number;
  role: string;
}

@Service()
export class TripsService {
  private readonly api = inject(ApiClient);

  getById(tripId: number) {
    return this.api.get<TripDetailsDto>(`/api/trips/${tripId}`);
  }

  isOwner(tripId: number) {
    return this.api.get<PlannerAccount>('/api/test/protected').pipe(
      switchMap(({ plannerUserId }) =>
        plannerUserId == null
          ? of(false)
          : this.api
              .get<{ items: TripMember[] }>(`/api/trips/${tripId}/members?role=Owner&pageSize=1`)
              .pipe(
                map(({ items }) =>
                  items.some(({ userId, role }) => userId === plannerUserId && role === 'Owner'),
                ),
              ),
      ),
    );
  }
}
