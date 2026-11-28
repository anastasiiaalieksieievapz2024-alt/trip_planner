import { Component, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { ApiRequestError } from '../../../core/http/api-request-error';
import { Autofocus } from '../../../shared/directives/autofocus';
import { PageHeading } from '../../../shared/page-heading/page-heading';
import { TripDetailsResult } from '../trip-resolver';
import { tripRequestMessages } from '../trip-request-messages';
import { TripsService, TripWriteDto } from '../trips';
import { nonBlank, tripDateRange } from './trip-form-validators';

@Component({
  imports: [ReactiveFormsModule, RouterLink, Autofocus, PageHeading],
  selector: 'app-trip-form',
  styleUrl: './trip-form.css',
  templateUrl: './trip-form.html',
})
export class TripForm {
  readonly mode = input.required<'create' | 'edit'>();
  readonly result = input<TripDetailsResult>();

  private readonly trips = inject(TripsService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly errors = signal<string[]>([]);
  protected readonly serverValidationErrors = signal<string[]>([]);
  protected readonly saving = signal(false);
  protected readonly form = inject(FormBuilder).nonNullable.group(
    {
      tripName: ['', [Validators.required, nonBlank, Validators.maxLength(150)]],
      destination: ['', [Validators.required, nonBlank, Validators.maxLength(200)]],
      startDate: ['', Validators.required],
      endDate: ['', Validators.required],
      tripCategoryId: [0, Validators.min(1)],
      routeId: [0],
      description: ['', Validators.maxLength(2000)],
      planningNotes: ['', Validators.maxLength(1000)],
      isPublic: [false],
    },
    { validators: tripDateRange },
  );
  protected readonly options = rxResource({
    params: () => {
      const mode = this.mode();
      const result = this.result();
      return mode === 'create' || (result?.status === 'loaded' && result.trip.canManage)
        ? mode
        : undefined;
    },
    stream: ({ params }) =>
      forkJoin({
        categories: this.trips.categories(),
        routes: params === 'create' ? this.trips.routeTemplates() : of([]),
      }),
  });

  constructor() {
    effect(() => {
      const result = this.result();
      const route = this.form.controls.routeId;
      route.setValidators(this.mode() === 'create' ? Validators.min(1) : null);
      this.form.reset(
        result?.status === 'loaded'
          ? {
              ...result.trip,
              description: result.trip.description ?? '',
              planningNotes: result.trip.planningNotes ?? '',
            }
          : {},
      );
      this.errors.set([]);
      this.serverValidationErrors.set([]);
      this.saving.set(false);
    });
    this.form.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => {
      this.serverValidationErrors.set([]);
    });
  }

  protected fieldError(field: keyof TripForm['form']['controls']): string | null {
    const control = this.form.controls[field];
    if (!control.touched) return null;
    if (control.hasError('required')) return 'Обов’язкове поле.';
    if (control.hasError('blank')) return 'Введіть текст, окрім пробілів.';
    const length: { requiredLength: number } | null = control.getError('maxlength');
    if (length) return `Максимальна довжина — ${length.requiredLength} символів.`;
    if (control.hasError('min')) {
      return field === 'routeId' ? 'Виберіть шаблон маршруту.' : 'Виберіть категорію.';
    }
    if (field === 'endDate' && this.form.hasError('dateRange')) {
      return 'Дата завершення має бути не раніше дати початку.';
    }
    return null;
  }

  protected save() {
    if (this.saving() || !this.options.hasValue()) return;

    this.errors.set([]);
    this.serverValidationErrors.set([]);
    this.form.markAllAsTouched();
    if (this.form.invalid) return;

    const { routeId, ...fields } = this.form.getRawValue();
    const creating = this.mode() === 'create';
    const result = this.result();
    const trip: TripWriteDto = {
      ...fields,
      tripName: fields.tripName.trim(),
      destination: fields.destination.trim(),
      description: fields.description || null,
      planningNotes: fields.planningNotes || null,
    };

    const ownedTrip = result?.status === 'loaded' && result.trip.canManage ? result.trip : null;
    const request = creating
      ? this.trips.create({ ...trip, routeId })
      : ownedTrip && this.trips.update(ownedTrip.tripId, trip);
    if (!request) return;

    this.saving.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (saved) => {
        if (this.result() !== result || this.mode() !== (creating ? 'create' : 'edit')) return;
        this.saving.set(false);
        void this.router.navigate(['/trips', saved.tripId], {
          state: { tripSaved: creating ? 'created' : 'updated' },
        });
      },
      error: (error: unknown) => {
        if (this.result() !== result || this.mode() !== (creating ? 'create' : 'edit')) return;
        this.saving.set(false);
        if (error instanceof ApiRequestError && [400, 422].includes(error.response.status)) {
          this.serverValidationErrors.set(tripRequestMessages(error, 'Сервер відхилив дані.'));
        } else {
          this.errors.set(tripRequestMessages(error, 'Не вдалося зберегти поїздку.'));
        }
      },
    });
  }
}
