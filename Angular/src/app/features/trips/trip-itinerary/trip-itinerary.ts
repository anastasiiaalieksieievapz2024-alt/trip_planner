import { ActionDialog } from '../../../shared/action-dialog';
import { ConfirmDialog } from '../../../shared/confirm-dialog';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { CollaborationApi, CommentPath } from '../../collaboration/collaboration-api';
import { CommentsPanel } from '../../collaboration/comments-panel';
import { tripRequestMessages } from '../trip-request-messages';
import {
  bookingLabel,
  canPreview,
  duration,
  eventCategory,
  eventCategories,
  presentFile,
  transportModes,
} from '../travel-ui';
import { Booking, ItineraryItem, StopWriteDto, TripsService } from '../trips';
import { buildMapStops } from './map-stops';
import { StopForm, stopTypeId } from './stop-form';
import { TripMap } from './trip-map';

@Component({
  selector: 'app-trip-itinerary',
  imports: [ActionDialog, ConfirmDialog, DatePipe, DecimalPipe, TripMap, StopForm, CommentsPanel],
  templateUrl: './trip-itinerary.html',
  styleUrl: './trip-itinerary.css',
})
export class TripItinerary {
  readonly tripId = input.required<number>();
  readonly canManage = input(false);
  readonly canCollaborate = input(false);
  readonly mode = input<'itinerary' | 'map' | 'bookings'>('itinerary');
  readonly coverUrl = input('');
  readonly startDate = input('');
  protected readonly canPreview = canPreview;
  protected readonly bookingLabel = bookingLabel;
  protected readonly eventCategory = eventCategory;
  protected readonly categories = eventCategories;
  protected readonly modes = transportModes;
  protected readonly duration = duration;
  protected readonly day = signal('');
  protected readonly category = signal('');
  protected readonly transport = signal('');
  protected readonly removingBooking = signal<Booking | null>(null);
  protected readonly expanded = signal<number | null>(null);
  private readonly trips = inject(TripsService);
  private readonly api = inject(CollaborationApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly selected = signal<number | null>(null);
  protected readonly bookingToEdit = signal<Booking | null>(null);
  protected readonly editing = signal<'new' | ItineraryItem | null>(null);
  protected readonly removing = signal<ItineraryItem | null>(null);
  protected readonly commentItem = signal<number | null>(null);
  protected readonly accessRequested = signal(false);
  protected readonly checkingAccess = signal(false);
  protected readonly memberCanEdit = signal(false);
  protected readonly canEdit = computed(
    () => this.canManage() || this.canCollaborate() || this.memberCanEdit(),
  );
  protected readonly pending = signal(false);
  protected readonly errors = signal<string[]>([]);
  protected readonly status = signal('');
  protected readonly itinerary = rxResource({
    params: this.tripId,
    stream: ({ params }) => this.trips.itinerary(params),
  });
  protected readonly items = computed(() =>
    this.itinerary.hasValue() ? this.itinerary.value() : [],
  );
  protected readonly days = computed(() => [
    ...new Set(this.items().map((item) => item.startDateTime.slice(0, 10))),
  ]);
  protected readonly filtered = computed(() =>
    this.items().filter(
      (item) =>
        (!this.day() || item.startDateTime.startsWith(this.day())) &&
        (!this.category() || eventCategory(item.type).name === this.category()) &&
        (!this.transport() || item.transportMode === this.transport()),
    ),
  );
  protected readonly timeline = computed(() => {
    const groups = new Map<string, ItineraryItem[]>();
    for (const item of this.filtered()) {
      const day = item.startDateTime.slice(0, 10);
      if (!groups.has(day)) groups.set(day, []);
      groups.get(day)!.push(item);
    }
    return Array.from(groups, ([day, items]) => ({
      day,
      items,
      number:
        Math.round(
          (Date.parse(day) - Date.parse(this.startDate() || this.days()[0] || day)) / 86_400_000,
        ) + 1,
    }));
  });
  protected readonly bookings = computed(() =>
    this.items().flatMap((item) => (item.bookings ?? []).map((booking) => ({ item, booking }))),
  );
  protected readonly stops = computed(() => {
    const visible = new Set(this.filtered().map((item) => item.itemId));
    const items = new Map(this.items().map((item) => [item.itemId, item]));
    return buildMapStops(this.items())
      .filter((stop) => visible.has(stop.itemId))
      .map((stop) => ({
        ...stop,
        event: items.get(stop.itemId),
      }));
  });
  protected readonly mappedIds = computed(() => new Set(this.stops().map(({ itemId }) => itemId)));

  protected readonly editorTitle = computed(() => {
    const creating = this.editing() === 'new';
    if (this.mode() === 'bookings') return creating ? 'Додавання бронювання' : 'Редагування бронювання';
    return creating ? 'Додавання події' : 'Редагування події';
  });

  protected editBooking(item: ItineraryItem, booking: Booking) {
    this.errors.set([]);
    this.bookingToEdit.set(booking);
    this.editing.set(item);
  }

  protected editEvent(item: 'new' | ItineraryItem | null) {
    this.errors.set([]);
    this.bookingToEdit.set(null);
    this.editing.set(item);
  }

  protected readonly initial = computed(() => {
    const item = this.editing();
    return item && item !== 'new'
      ? {
          ...item,
          description: item.description ?? null,
          notes: item.notes ?? '',
          transportMode: item.transportMode ?? '',
          booking: this.bookingToEdit() ?? item.bookings?.[0],
          itineraryItemTypeId: item.itineraryItemTypeId ?? stopTypeId(item.type),
        }
      : null;
  });

  protected itemComments(itemId: number): CommentPath {
    return `/trips/${this.tripId()}/itinerary/${itemId}/comments`;
  }

  protected selectOnMap(itemId: number) {
    this.selected.set(itemId);
    this.expanded.set(itemId);
  }

  protected selectFromMap(itemId: number) {
    this.selectOnMap(itemId);
    if (this.mode() === 'itinerary') {
      requestAnimationFrame(() =>
        document.getElementById(`event-${itemId}`)?.scrollIntoView({ block: 'nearest' }),
      );
    }
  }

  protected file(booking: Booking, preview: boolean) {
    if (!booking.fileName || !booking.bookingId) return;
    const fileName = booking.fileName;
    this.trips
      .file(this.tripId(), 'bookings', booking.bookingId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (blob) => presentFile(blob, fileName, preview),
        error: (error: unknown) =>
          this.errors.set(tripRequestMessages(error, 'Не вдалося отримати підтвердження.')),
      });
  }

  protected deleteBooking(booking: Booking) {
    if (!this.canEdit() || this.pending() || !booking.bookingId) return;
    this.mutate(this.trips.deleteBooking(this.tripId(), booking.bookingId), 'Бронювання видалено.');
  }

  protected checkAccess() {
    if (this.checkingAccess()) return;
    this.accessRequested.set(true);
    this.checkingAccess.set(true);
    // The members endpoint requires participation or ownership for this trip.
    this.api
      .members(this.tripId())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.memberCanEdit.set(true);
          this.checkingAccess.set(false);
        },
        error: () => this.checkingAccess.set(false),
      });
  }

  protected save(stop: StopWriteDto) {
    const item = this.editing();
    if (!item || !this.canEdit() || this.pending()) return;
    const request =
      item === 'new'
        ? this.trips.addStop(this.tripId(), stop)
        : this.trips.updateStop(this.tripId(), item.itemId, stop);
    this.mutate(request, 'Зупинку збережено.');
  }

  protected deleteStop(item: ItineraryItem) {
    if (!this.canEdit() || this.pending()) return;
    this.mutate(this.trips.removeStop(this.tripId(), item.itemId), 'Зупинку видалено.');
  }

  private mutate(request: Observable<unknown>, status: string) {
    this.pending.set(true);
    this.errors.set([]);
    this.status.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.editing.set(null);
        this.removing.set(null);
        this.removingBooking.set(null);
        this.pending.set(false);
        this.status.set(status);
        this.itinerary.reload();
      },
      error: (error: unknown) => {
        this.pending.set(false);
        this.errors.set(tripRequestMessages(error, 'Не вдалося змінити зупинку.'));
      },
    });
  }
}
