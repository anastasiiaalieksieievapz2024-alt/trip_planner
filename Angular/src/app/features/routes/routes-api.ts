import { inject, Service } from '@angular/core';
import { ApiClient } from '../../core/http/api-client';
import type { StopWriteDto } from '../trips/trips';

export type RoutePoint = StopWriteDto & { routePointId: number; sequence: number };
export interface RouteWrite {
  name: string;
  description: string | null;
  points?: (StopWriteDto & { sequence: number })[];
}
export interface PlannerRoute {
  routeId: number;
  ownerId: number;
  name: string;
  description: string | null;
  isShared: boolean;
  tripId: number | null;
  points: RoutePoint[];
}

@Service()
export class RoutesApi {
  private readonly api = inject(ApiClient);

  list() {
    return this.api.get<PlannerRoute[]>('/routes');
  }
  get(id: number) {
    return this.api.get<PlannerRoute>(`/routes/${id}`);
  }
  create(body: RouteWrite) {
    return this.api.post<PlannerRoute>('/routes', body);
  }
  copy(id: number) {
    return this.api.post<PlannerRoute>(`/routes/${id}/copy`, {});
  }
  update(id: number, body: RouteWrite) {
    return this.api.put<PlannerRoute>(`/routes/${id}`, body);
  }
  remove(id: number) {
    return this.api.delete(`/routes/${id}`);
  }

  share(id: number, isShared?: boolean) {
    return this.api.post<{ routeId: number; isShared: boolean; url: string }>(
      `/routes/${id}/share`,
      isShared === undefined ? {} : { isShared },
    );
  }
}
