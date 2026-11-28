import { Component, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { PageHeading } from '../../../shared/page-heading/page-heading';
import { TripDateRangePipe } from '../trip-date-range-pipe';
import { tripRequestMessages } from '../trip-request-messages';
import { TripDetailsResult } from '../trip-resolver';
import { TripsService } from '../trips';

@Component({
  imports: [RouterLink, TripDateRangePipe, PageHeading],
  selector: 'app-trip-details',
  styleUrl: './trip-details.css',
  templateUrl: './trip-details.html',
})
export class TripDetails {
  readonly result = input.required<TripDetailsResult>();

  private readonly trips = inject(TripsService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly deletion = signal<'idle' | 'confirm' | 'deleting' | 'deleted'>('idle');
  protected readonly deleteErrors = signal<string[]>([]);
  protected readonly saved = inject(Router).currentNavigation()?.extras.state?.['tripSaved'];

  constructor() {
    effect(() => {
      this.result();
      this.deletion.set('idle');
      this.deleteErrors.set([]);
    });
  }

  protected deleteTrip() {
    const result = this.result();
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
          if (this.result() === result) this.deletion.set('deleted');
        },
        error: (error: unknown) => {
          if (this.result() !== result) return;
          this.deletion.set('idle');
          this.deleteErrors.set(tripRequestMessages(error, 'Не вдалося видалити поїздку.'));
        },
      });
  }
}
