import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { permissionsFrom } from '../../core/auth/auth-guard';
import { AuthSession } from '../../core/auth/auth-session';
import { TripForm } from '../trips/trip-form/trip-form';
import { TripDetailsDto } from '../trips/trips';

@Component({
  selector: 'app-home-page',
  imports: [RouterLink, TripForm],
  templateUrl: './home-page.html',
  styleUrl: './home-page.css',
})
export class HomePage {
  private readonly router = inject(Router);
  private readonly token = toSignal(inject(AuthSession).token(), { initialValue: null });
  protected readonly canCreate = computed(() => {
    const permissions = permissionsFrom(this.token() ?? '');
    return permissions.has('create:trips') && permissions.has('read:routes');
  });
  protected readonly creating = signal(false);

  protected saveTrip(trip: TripDetailsDto) {
    this.creating.set(false);
    void this.router.navigate(['/trips', trip.tripId], { state: { tripSaved: 'created' } });
  }
}
