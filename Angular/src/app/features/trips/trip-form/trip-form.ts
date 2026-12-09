import { Component, computed, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { forkJoin, of } from 'rxjs';
import { ApiRequestError } from '../../../core/http/api-request-error';
import { Autofocus } from '../../../shared/directives/autofocus';
import { ActionDialog } from '../../../shared/action-dialog';
import { TripDetailsResult } from '../trip-resolver';
import { tripRequestMessages } from '../trip-request-messages';
import { TripDetailsDto, TripsService, TripWriteDto } from '../trips';
import { tripStatuses, tripCategory } from '../travel-ui';
import { nonBlank, tripDateRange } from './trip-form-validators';

@Component({
  imports: [ActionDialog, ReactiveFormsModule, Autofocus],
  selector: 'app-trip-form',
  styleUrl: './trip-form.css',
  templateUrl: './trip-form.html',
})
export class TripForm {
  readonly mode = input.required<'create' | 'edit'>();
  readonly result = input<TripDetailsResult>();
  readonly selectedTripId = input<number>();
  readonly embedded = input(false);
  readonly dismissed = output<void>();
  readonly saved = output<TripDetailsDto>();

  private readonly trips = inject(TripsService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly selectedTrip = rxResource({
    params: this.selectedTripId,
    stream: ({ params }) => this.trips.getById(params),
  });
  protected readonly editResult = computed<TripDetailsResult | undefined>(() => {
    if (this.selectedTrip.hasValue()) return { status: 'loaded', trip: this.selectedTrip.value() };
    return this.result();
  });

  protected readonly categoryLabel = tripCategory;
  protected readonly statuses = tripStatuses;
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
      coverUrl: ['', Validators.maxLength(1600)],
      travelType: ['solo'],
      status: ['planned'],
    },
    { validators: tripDateRange },
  );
  protected readonly options = rxResource({
    params: () => {
      const mode = this.mode();
      const result = this.editResult();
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
      const result = this.editResult();
      this.form.reset(
        result?.status === 'loaded'
          ? {
              ...result.trip,
              routeId: 0,
              description: result.trip.description ?? '',
              planningNotes: result.trip.planningNotes ?? '',
              coverUrl: result.trip.coverUrl ?? '',
              travelType: result.trip.travelType ?? ((result.trip.memberNames?.length ?? 0) > 1 ? 'group' : 'solo'),
              status: result.trip.status ?? 'planned',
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

  protected cancel() {
    if (this.embedded()) {
      this.dismissed.emit();
    } else {
      const result = this.editResult();
      void this.router.navigate(result?.status === 'loaded' ? ['/trips', result.trip.tripId] : ['/trips']);
    }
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
    const result = this.editResult();
    const trip: TripWriteDto = {
      ...fields,
      tripName: fields.tripName.trim(),
      destination: fields.destination.trim(),
      description: fields.description || null,
      planningNotes: fields.planningNotes || null,
    };

    const ownedTrip = result?.status === 'loaded' && result.trip.canManage ? result.trip : null;
    const request = creating
      ? this.trips.create({ ...trip, routeId, ...(routeId === 0 ? { startEmpty: true } : {}) })
      : ownedTrip && this.trips.update(ownedTrip.tripId, trip);
    if (!request) return;

    this.saving.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (saved) => {
        if (this.editResult() !== result || this.mode() !== (creating ? 'create' : 'edit')) return;
        this.saving.set(false);
        if (this.embedded()) {
          this.saved.emit(saved);
          return;
        }
        void this.router.navigate(['/trips', saved.tripId], {
          state: { tripSaved: creating ? 'created' : 'updated' },
        });
      },
      error: (error: unknown) => {
        if (this.editResult() !== result || this.mode() !== (creating ? 'create' : 'edit')) return;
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
