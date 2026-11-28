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
  tripCategoryId: number;
  category: string;
  isPublic: boolean;
  canManage: boolean;
  planningNotes: string | null;
}

export interface TripWriteDto {
  tripName: string;
  destination: string;
  startDate: string;
  endDate: string;
  description: string | null;
  planningNotes: string | null;
  tripCategoryId: number;
  isPublic: boolean;
}

export interface TripCategoryDto {
  tripCategoryId: number;
  name: string;
}

interface TripPage {
  items: TripDetailsDto[];
  totalPages: number;
}

interface RouteTemplateDto {
  routeId: number;
  name: string;
  tripId: number | null;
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

  list(page: number, destination: string) {
    const query = new URLSearchParams({ page: String(page) });
    if (destination) query.set('destination', destination);
    return this.api.get<TripPage>(`/api/trips?${query}`);
  }

  getById(tripId: number) {
    return this.api.get<TripDetailsDto>(`/api/trips/${tripId}`);
  }

  create(trip: TripWriteDto & { routeId: number }) {
    return this.api.post<TripDetailsDto>('/api/trips', trip);
  }

  update(tripId: number, trip: TripWriteDto) {
    return this.api.put<TripDetailsDto>(`/api/trips/${tripId}`, trip);
  }

  delete(tripId: number) {
    return this.api.delete(`/api/trips/${tripId}`);
  }

  categories() {
    return this.api.get<TripCategoryDto[]>('/api/trips/categories');
  }

  routeTemplates() {
    return this.api.get<RouteTemplateDto[]>('/api/routes').pipe(
      map((routes) => routes.filter((route) => route.tripId == null)),
    );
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
