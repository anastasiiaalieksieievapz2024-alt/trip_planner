import { Component } from '@angular/core';
import { TripList } from './trip-list/trip-list';

@Component({
  selector: 'app-trips-page',
  imports: [TripList],
  templateUrl: './trips-page.html',
  styleUrl: './trips-page.css',
})
export class TripsPage {}
