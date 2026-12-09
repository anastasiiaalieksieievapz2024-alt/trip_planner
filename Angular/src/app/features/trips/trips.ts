import { inject, Service } from '@angular/core';
import { EMPTY, expand, map, of, reduce, switchMap } from 'rxjs';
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
  routeId?: number | null;
  coverUrl?: string | null;
  travelType?: string | null;
  status?: string | null;
  memberNames?: string[];
  canCollaborate?: boolean;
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
  coverUrl?: string;
  travelType?: string;
  status?: string;
}

export interface TripCategoryDto {
  tripCategoryId: number;
  name: string;
}

interface TripPage {
  items: TripDetailsDto[];
  totalCount: number;
  totalPages: number;
}

interface RouteTemplateDto {
  routeId: number;
  name: string;
  tripId: number | null;
}

export interface ItineraryItem {
  itemId: number;
  title: string;
  type: string;
  itineraryItemTypeId?: number;
  startDateTime: string;
  endDateTime: string;
  address: string | null;
  latitude: number | null;
  longitude: number | null;
  description?: string | null;
  notes?: string | null;
  transportMode?: string | null;
  bookings?: Booking[];

}

export interface Booking {
  bookingId?: number;
  bookingNumber: string;
  provider: string;
  status: string;
  price: number;
  currency?: string | null;
  bookingDate?: string | null;
  confirmationDetails: string | null;
  fileName?: string | null;
  fileContent?: string;
  removeFile?: boolean;
}

export interface TripDocument {
  id: number;
  name: string;
  category: string;
  required: boolean;
  ready: boolean;
  expiresOn: string | null;
  fileName?: string | null;
  fileContent?: string;
  removeFile?: boolean;
}

export interface StopWriteDto {
  itineraryItemTypeId: number;
  title: string;
  description: string | null;
  startDateTime: string;
  endDateTime: string;
  address: string | null;
  latitude: number | null;
  longitude: number | null;
  notes?: string;
  transportMode?: string;
  booking?: Booking;
}

interface ItineraryPage {
  items: ItineraryItem[];
  page: number;
  totalPages: number;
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

  list(page: number, search: string, status = '', sort = '', travelType = '') {
    const query = new URLSearchParams({ page: String(page) });
    if (search) query.set('search', search);
    if (status) query.set('status', status);
    if (travelType) query.set('travelType', travelType);
    if (sort) {
      const [field, direction] = sort.split(':');
      query.set('sortBy', field);
      query.set('sortDirection', direction);
    }
    return this.api.get<TripPage>(`/trips?${query}`);
  }

  importDemo() {
    return this.api.post<{ imported: number }>('/trips/demo', {});
  }

  documents(tripId: number) {
    return this.api.get<TripDocument[]>(`/trips/${tripId}/documents`);
  }

  saveDocument(tripId: number, document: Omit<TripDocument, 'id'>, id?: number) {
    return id === undefined
      ? this.api.post<TripDocument>(`/trips/${tripId}/documents`, document)
      : this.api.put<TripDocument>(`/trips/${tripId}/documents/${id}`, document);
  }

  deleteDocument(tripId: number, id: number) {
    return this.api.delete(`/trips/${tripId}/documents/${id}`);
  }

  deleteBooking(tripId: number, id: number) {
    return this.api.delete(`/trips/${tripId}/bookings/${id}`);
  }

  file(tripId: number, collection: 'documents' | 'bookings', id: number) {
    return this.api.file(`/trips/${tripId}/${collection}/${id}/file`);
  }

  getById(tripId: number) {
    return this.api.get<TripDetailsDto>(`/trips/${tripId}`);
  }

  create(trip: TripWriteDto & { routeId: number; startEmpty?: boolean }) {
    return this.api.post<TripDetailsDto>('/trips', trip);
  }

  update(tripId: number, trip: TripWriteDto) {
    return this.api.put<TripDetailsDto>(`/trips/${tripId}`, trip);
  }

  delete(tripId: number) {
    return this.api.delete(`/trips/${tripId}`);
  }

  categories() {
    return this.api.get<TripCategoryDto[]>('/trips/categories');
  }

  routeTemplates() {
    return this.api
      .get<RouteTemplateDto[]>('/routes')
      .pipe(map((routes) => routes.filter((route) => route.tripId == null)));
  }

  itinerary(tripId: number) {
    const loadPage = (page: number) =>
      this.api.get<ItineraryPage>(
        `/trips/${tripId}/itinerary?page=${page}&pageSize=100&sortBy=startDateTime`,
      );
    return loadPage(1).pipe(
      expand(({ page, totalPages }) => (page < totalPages ? loadPage(page + 1) : EMPTY)),
      reduce((items, page) => items.concat(page.items), [] as ItineraryItem[]),
    );
  }

  addStop(tripId: number, stop: StopWriteDto) {
    return this.api.post<ItineraryItem>(`/trips/${tripId}/itinerary`, stop);
  }

  updateStop(tripId: number, itemId: number, stop: StopWriteDto) {
    return this.api.put<ItineraryItem>(`/trips/${tripId}/itinerary/${itemId}`, stop);
  }

  removeStop(tripId: number, itemId: number) {
    return this.api.delete(`/trips/${tripId}/itinerary/${itemId}`);
  }

  isOwner(tripId: number) {
    return this.api
      .get<PlannerAccount>('/test/protected')
      .pipe(
        switchMap(({ plannerUserId }) =>
          plannerUserId == null
            ? of(false)
            : this.api
                .get<{ items: TripMember[] }>(`/trips/${tripId}/members?role=Owner&pageSize=1`)
                .pipe(
                  map(({ items }) =>
                    items.some(({ userId, role }) => userId === plannerUserId && role === 'Owner'),
                  ),
                ),
        ),
      );
  }
}
