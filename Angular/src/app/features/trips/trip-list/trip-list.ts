import { Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { TripDateRangePipe } from '../trip-date-range-pipe';
import { TripsService } from '../trips';

@Component({
  imports: [RouterLink, TripDateRangePipe],
  selector: 'app-trip-list',
  styleUrl: './trip-list.css',
  templateUrl: './trip-list.html',
})
export class TripList {
  private readonly trips = inject(TripsService);
  private readonly query = signal({ page: 1, destination: '' });

  protected readonly destinationDraft = signal('');
  protected readonly page = computed(() => this.query().page);
  protected readonly appliedDestination = computed(() => this.query().destination);
  protected readonly collection = rxResource({
    params: this.query,
    stream: ({ params }) => this.trips.list(params.page, params.destination),
  });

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
      query.page === 1 && query.destination === destination ? query : { page: 1, destination },
    );
  }
}
