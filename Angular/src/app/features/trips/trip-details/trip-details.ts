import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { parseTripId } from '../trip-id';

@Component({
  imports: [RouterLink],
  selector: 'app-trip-details',
  styleUrl: './trip-details.css',
  templateUrl: './trip-details.html',
})
export class TripDetails {
  readonly tripId = input.required<string>();
  protected readonly id = computed(() => parseTripId(this.tripId()));
}
