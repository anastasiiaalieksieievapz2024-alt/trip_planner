import { Component, computed, DestroyRef, effect, ElementRef, inject, input, signal, viewChildren } from '@angular/core';
import { rxResource, takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { switchMap } from 'rxjs';
import { CommentsPanel } from '../../collaboration/comments-panel';
import { MembersPanel } from '../../collaboration/members-panel';
import type { CommentPath } from '../../collaboration/collaboration-api';
import { ConfirmDialog } from '../../../shared/confirm-dialog';
import { TripForm } from '../trip-form/trip-form';
import { PageHeading } from '../../../shared/page-heading/page-heading';
import { ShareLink } from '../../../shared/share-link';
import { TripDateRangePipe } from '../trip-date-range-pipe';
import { TripItinerary } from '../trip-itinerary/trip-itinerary';
import { tripRequestMessages } from '../trip-request-messages';
import { TripDetailsResult } from '../trip-resolver';
import { initials, travelCover, tripStatus, tripCategory } from '../travel-ui';
import { TripDocuments } from './trip-documents';
import { TripDetailsDto, TripsService } from '../trips';

@Component({
  imports: [
    ConfirmDialog,
    TripForm,
    RouterLink,
    DatePipe,
    TripDocuments,
    TripDateRangePipe,
    PageHeading,
    TripItinerary,
    MembersPanel,
    CommentsPanel,
    ShareLink,
  ],
  selector: 'app-trip-details',
  styleUrl: './trip-details.css',
  templateUrl: './trip-details.html',
})
export class TripDetails {
  readonly result = input.required<TripDetailsResult>();

  private readonly trips = inject(TripsService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly categoryLabel = tripCategory;
  protected readonly deletion = signal<'idle' | 'confirm' | 'deleting' | 'deleted'>('idle');
  protected readonly editing = signal(false);
  protected readonly updated = signal<{ previous: TripDetailsResult; trip: TripDetailsDto } | null>(null);
  protected readonly currentResult = computed<TripDetailsResult>(() => {
    const result = this.result();
    const updated = this.updated();
    return updated?.previous === result ? { status: 'loaded', trip: updated.trip } : result;
  });
  protected readonly deleteErrors = signal<string[]>([]);
  protected readonly tabs = [
    { id: 'overview', label: 'Огляд' },
    { id: 'itinerary', label: 'Маршрут' },
    { id: 'map', label: 'Карта' },
    { id: 'bookings', label: 'Бронювання' },
    { id: 'members', label: 'Учасники' },
    { id: 'documents', label: 'Документи' },
    { id: 'comments', label: 'Коментарі' },
  ] as const;
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly routeParams = toSignal(this.route.queryParamMap);
  protected readonly tab = signal<(typeof this.tabs)[number]['id']>('overview');
  protected readonly focusedTab = signal<(typeof this.tabs)[number]['id'] | null>(null);
  private readonly tabButtons = viewChildren<ElementRef<HTMLButtonElement>>('tabButton');
  protected readonly cover = travelCover;
  protected readonly initials = initials;
  protected readonly tripStatus = tripStatus;
  protected readonly overviewTrip = computed(() => {
    const result = this.currentResult();
    return this.tab() === 'overview' && result.status === 'loaded' && result.trip.memberNames
      ? result.trip
      : undefined;
  });
  protected readonly overviewEvents = rxResource({
    params: () => this.overviewTrip()?.tripId,
    stream: ({ params }) => this.trips.itinerary(params),
  });
  protected readonly overviewDocs = rxResource({
    params: () => {
      const trip = this.overviewTrip();
      return trip && (trip.canManage || trip.memberNames?.length) ? trip.tripId : undefined;
    },
    stream: ({ params }) => this.trips.documents(params),
  });
  protected readonly upcoming = computed(() => {
    const events = this.overviewEvents.hasValue() ? this.overviewEvents.value() : [];
    return events.filter((event) => new Date(event.endDateTime) >= new Date()).slice(0, 3);
  });
  protected readonly bookingCount = computed(() =>
    this.overviewEvents.hasValue()
      ? this.overviewEvents.value().flatMap((event) => event.bookings ?? [])
      : [],
  );
  protected readonly sharing = signal(false);
  protected readonly changingVisibility = signal(false);
  protected readonly sharePending = signal(false);
  protected readonly shareErrors = signal<string[]>([]);
  protected readonly saved = inject(Router).currentNavigation()?.extras.state?.['tripSaved'];

  constructor() {
    effect(() => {
      const params = this.routeParams();
      this.tab.set(this.tabs.find(({ id }) => id === params?.get('tab'))?.id ?? 'overview');
      if (params?.get('action') === 'delete') this.deletion.set('confirm');
    });
    effect(() => {
      this.result();
      this.editing.set(false);
      this.changingVisibility.set(false);
      this.deletion.set(
        this.route.snapshot.queryParamMap.get('action') === 'delete' ? 'confirm' : 'idle',
      );
      this.deleteErrors.set([]);
      this.sharing.set(false);
      this.sharePending.set(false);
      this.shareErrors.set([]);
    });
  }

  protected cancelDelete() {
    this.deletion.set('idle');
    this.deleteErrors.set([]);
    if (this.route.snapshot.queryParamMap.has('action')) {
      void this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { action: null },
        queryParamsHandling: 'merge',
        replaceUrl: true,
      });
    }
  }

  protected saveTrip(trip: TripDetailsDto) {
    const previous = this.result();
    const current = this.currentResult();
    if (current.status !== 'loaded' || current.trip.tripId !== trip.tripId) return;
    this.updated.set({ previous, trip: { ...current.trip, ...trip } });
    this.editing.set(false);
  }

  protected openTab(id: (typeof this.tabs)[number]['id']) {
    this.tab.set(id);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { tab: id === 'overview' ? null : id, action: null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected focusTab(id: (typeof this.tabs)[number]['id']) {
    this.tabButtons().find(({ nativeElement }) => nativeElement.id === 'trip-tab-' + id)
      ?.nativeElement.focus();
  }

  protected onTabKeydown(event: KeyboardEvent, index: number) {
    const count = this.tabs.length;
    let next: number;
    switch (event.key) {
      case 'ArrowLeft': next = (index + count - 1) % count; break;
      case 'ArrowRight': next = (index + 1) % count; break;
      case 'Home': next = 0; break;
      case 'End': next = count - 1; break;
      default: return;
    }
    event.preventDefault();
    this.focusTab(this.tabs[next].id);
  }

  protected resetTabFocus(event: FocusEvent) {
    if (!(event.currentTarget as HTMLElement).contains(event.relatedTarget as Node | null)) {
      this.focusedTab.set(null);
    }
  }

  protected readonly confirmedBookings = computed(
    () =>
      this.bookingCount().filter((booking) => booking.status.toLowerCase() === 'confirmed').length,
  );
  protected readonly readyDocs = computed(() =>
    this.overviewDocs.hasValue()
      ? this.overviewDocs
          .value()
          .filter(
            (doc) =>
              doc.ready && (!doc.expiresOn || new Date(`${doc.expiresOn}T23:59:59`) >= new Date()),
          ).length
      : 0,
  );

  protected tripDays(start: string, end: string) {
    return Math.round((Date.parse(end) - Date.parse(start)) / 86_400_000) + 1;
  }

  protected tripLink(id: number) {
    return new URL(`trips/${id}`, document.baseURI).href;
  }

  protected tripComments(id: number): CommentPath {
    return `/trips/${id}/comments`;
  }

  protected setVisibility() {
    const result = this.currentResult();
    if (result.status !== 'loaded' || !result.trip.canManage || this.sharePending()) return;
    const { tripId } = result.trip;
    const isPublic = !result.trip.isPublic;
    this.sharePending.set(true);
    this.shareErrors.set([]);
    this.trips
      .getById(tripId)
      .pipe(
        switchMap(
          ({
            tripName,
            destination,
            startDate,
            endDate,
            description,
            planningNotes,
            tripCategoryId,
            coverUrl,
            status,
            travelType,
          }) =>
            this.trips.update(tripId, {
              tripName,
              destination,
              startDate,
              endDate,
              description,
              planningNotes,
              tripCategoryId,
              isPublic,
              coverUrl: coverUrl ?? undefined,
              status: status ?? undefined,
              travelType: travelType ?? undefined,
            }),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (trip) => {
          if (this.currentResult() !== result) return;
          this.updated.set({ previous: this.result(), trip: { ...result.trip, isPublic: trip.isPublic } });
          this.changingVisibility.set(false);
          this.sharePending.set(false);
        },
        error: (error: unknown) => {
          if (this.currentResult() !== result) return;
          this.shareErrors.set(tripRequestMessages(error, 'Не вдалося змінити видимість.'));
          this.sharePending.set(false);
        },
      });
  }

  protected deleteTrip() {
    const result = this.currentResult();
    if (this.deletion() !== 'confirm' || result.status !== 'loaded' || !result.trip.canManage) {
      return;
    }

    this.deletion.set('deleting');
    this.deleteErrors.set([]);
    this.trips
      .delete(result.trip.tripId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          if (this.currentResult() === result) this.deletion.set('deleted');
        },
        error: (error: unknown) => {
          if (this.currentResult() !== result) return;
          this.deletion.set('confirm');
          this.deleteErrors.set(tripRequestMessages(error, 'Не вдалося видалити поїздку.'));
        },
      });
  }
}
