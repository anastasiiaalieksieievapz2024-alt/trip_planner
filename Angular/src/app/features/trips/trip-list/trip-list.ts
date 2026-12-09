import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { ConfirmDialog } from '../../../shared/confirm-dialog';
import { TripForm } from '../trip-form/trip-form';
import { TripDateRangePipe } from '../trip-date-range-pipe';
import { AuthSession } from '../../../core/auth/auth-session';
import { permissionsFrom } from '../../../core/auth/auth-guard';
import { initials, travelCover, tripStatus, tripStatuses, tripCategory } from '../travel-ui';
import { tripRequestMessages } from '../trip-request-messages';
import { TripDetailsDto, TripsService } from '../trips';

@Component({
  imports: [ConfirmDialog, RouterLink, TripDateRangePipe, TripForm],
  selector: 'app-trip-list',
  styleUrl: './trip-list.css',
  templateUrl: './trip-list.html',
})
export class TripList {
  private readonly trips = inject(TripsService);
  private readonly router = inject(Router);
  private readonly query = signal({
    page: 1,
    destination: '',
    status: '',
    sort: '',
    travelType: '',
  });

  private readonly destroyRef = inject(DestroyRef);
  private readonly token = toSignal(inject(AuthSession).token(), { initialValue: null });
  private readonly permissions = computed(() => permissionsFrom(this.token() ?? ''));
  protected readonly categoryLabel = tripCategory;
  protected readonly canImport = computed(
    () => this.permissions().has('create:trips') && this.permissions().has('create:routes'),
  );
  protected readonly canCreate = computed(
    () => this.permissions().has('create:trips') && this.permissions().has('read:routes'),
  );
  protected readonly statuses = tripStatuses;
  protected readonly cover = travelCover;
  protected readonly statusLabel = tripStatus;
  protected readonly initials = initials;
  protected readonly importing = signal(false);
  protected readonly confirmingImport = signal(false);
  protected readonly editor = signal<'new' | number | null>(null);
  protected readonly removing = signal<TripDetailsDto | null>(null);
  protected readonly deleting = signal(false);
  protected readonly actionErrors = signal<string[]>([]);
  protected readonly message = signal('');
  protected readonly filter = this.query.asReadonly();

  protected readonly destinationDraft = signal('');
  protected readonly page = computed(() => this.query().page);
  protected readonly appliedDestination = computed(() => this.query().destination);
  protected readonly collection = rxResource({
    params: this.query,
    stream: ({ params }) =>
      this.trips.list(
        params.page,
        params.destination,
        params.status,
        params.sort,
        params.travelType,
      ),
  });

  protected updateFilter(field: 'status' | 'sort' | 'travelType', value: string) {
    this.query.update((query) => ({ ...query, [field]: value, page: 1 }));
  }

  protected importDemo() {
    if (!this.canImport() || this.importing()) return;
    this.importing.set(true);
    this.actionErrors.set([]);
    this.message.set('');
    this.trips
      .importDemo()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ imported }) => {
          this.importing.set(false);
          this.confirmingImport.set(false);
          this.message.set(
            imported
              ? `Додано демонстраційні подорожі (${imported}).`
              : 'Усі демонстраційні подорожі вже додано.',
          );
          this.destinationDraft.set('');
          const desired = {
            page: 1,
            destination: '',
            status: '',
            sort: 'startDate:asc',
            travelType: '',
          };
          const current = this.query();
          if (
            Object.entries(desired).every(
              ([key, value]) => current[key as keyof typeof desired] === value,
            )
          ) {
            this.collection.reload();
          } else {
            this.query.set(desired);
          }
        },
        error: (error: unknown) => {
          this.importing.set(false);
          this.actionErrors.set(tripRequestMessages(error, 'Не вдалося додати демо-подорожі.'));
        },
      });
  }

  protected saveTrip(trip: TripDetailsDto) {
    const creating = this.editor() === 'new';
    this.editor.set(null);
    if (creating) {
      void this.router.navigate(['/trips', trip.tripId], { state: { tripSaved: 'created' } });
    } else {
      this.message.set('Зміни збережено.');
      this.collection.reload();
    }
  }

  protected deleteTrip(trip: TripDetailsDto) {
    if (!trip.canManage || this.deleting()) return;
    this.deleting.set(true);
    this.actionErrors.set([]);
    this.trips.delete(trip.tripId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.deleting.set(false);
        this.removing.set(null);
        this.message.set('Поїздку видалено.');
        if (this.page() > 1 && this.collection.hasValue() && this.collection.value().items.length === 1) {
          this.changePage(-1);
        } else {
          this.collection.reload();
        }
      },
      error: (error: unknown) => {
        this.deleting.set(false);
        this.actionErrors.set(tripRequestMessages(error, 'Не вдалося видалити поїздку.'));
      },
    });
  }

  protected applyFilter(event: Event) {
    event.preventDefault();
    this.setDestination(this.destinationDraft().trim());
  }

  protected clearFilter() {
    this.setDestination('');
  }

  protected changePage(offset: number) {
    this.query.update((query) => ({ ...query, page: query.page + offset }));
  }

  private setDestination(destination: string) {
    this.destinationDraft.set(destination);
    this.query.update((query) =>
      query.page === 1 && query.destination === destination
        ? query
        : { ...query, page: 1, destination },
    );
  }
}
