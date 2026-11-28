import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { parseTripId } from '../trip-id';

@Component({
  imports: [RouterLink],
  selector: 'app-trip-form',
  styleUrl: './trip-form.css',
  templateUrl: './trip-form.html',
})
export class TripForm {
  readonly mode = input.required<'create' | 'edit'>();
  readonly tripId = input<string>();
  protected readonly id = computed(() => parseTripId(this.tripId()));
}
