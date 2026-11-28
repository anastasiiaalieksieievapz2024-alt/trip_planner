import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TripDateRangePipe } from '../trip-date-range-pipe';
import { TripDetailsResult } from '../trip-resolver';

@Component({
  imports: [RouterLink, TripDateRangePipe],
  selector: 'app-trip-details',
  styleUrl: './trip-details.css',
  templateUrl: './trip-details.html',
})
export class TripDetails {
  readonly result = input.required<TripDetailsResult>();
}
