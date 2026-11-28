import { Component } from '@angular/core';
import { PageHeading } from '../../shared/page-heading/page-heading';
import { TripList } from './trip-list/trip-list';

@Component({
  selector: 'app-trips-page',
  imports: [PageHeading, TripList],
  templateUrl: './trips-page.html',
})
export class TripsPage {}
