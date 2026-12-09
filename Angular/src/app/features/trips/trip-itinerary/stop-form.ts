import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { StopWriteDto } from '../trips';

import { bookingStatuses, eventCategories, readAttachment, transportModes } from '../travel-ui';

const stopTypes = eventCategories;

export function stopTypeId(name: string) {
  return stopTypes.find((type) => type.name === name)?.id ?? 0;
}

const blankStop = {
  itineraryItemTypeId: 4,
  title: '',
  description: '',
  startDateTime: '',
  endDateTime: '',
  address: '',
  latitude: null,
  longitude: null,
  notes: '',
  transportMode: '',
  bookingNumber: '',
  provider: '',
  price: 0,
  currency: 'EUR',
  bookingStatus: 'pending',
  confirmationDetails: '',
  removeFile: false,
};

@Component({
  selector: 'app-stop-form',
  imports: [ReactiveFormsModule],
  templateUrl: './stop-form.html',
})
export class StopForm {
  readonly initial = input<StopWriteDto | null>(null);
  readonly pending = input(false);
  readonly bookingMode = input(false);
  readonly templatePoint = input(false);
  readonly saved = output<StopWriteDto>();
  readonly canceled = output<void>();
  protected readonly types = stopTypes;
  protected readonly supportsType = (id: number) => stopTypes.some((type) => type.id === id);
  protected readonly modes = transportModes;
  protected readonly statuses = bookingStatuses;
  protected readonly showBooking = signal(false);
  protected readonly reading = signal(false);
  protected readonly fileError = signal('');
  protected readonly attachment = signal<Awaited<ReturnType<typeof readAttachment>> | null>(null);
  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly form = this.fb.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    itineraryItemTypeId: [4, Validators.min(1)],
    startDateTime: ['', Validators.required],
    endDateTime: ['', Validators.required],
    address: ['', Validators.maxLength(400)],
    description: ['', Validators.maxLength(2000)],
    latitude: this.fb.control<number | null>(null, [Validators.min(-90), Validators.max(90)]),
    longitude: this.fb.control<number | null>(null, [Validators.min(-180), Validators.max(180)]),
    notes: ['', Validators.maxLength(1000)],
    transportMode: [''],
    bookingNumber: ['', Validators.maxLength(100)],
    provider: ['', Validators.maxLength(150)],
    price: [0, [Validators.min(0), Validators.max(999999999)]],
    currency: ['EUR', Validators.pattern(/^[A-Z]{3}$/)],
    bookingStatus: ['pending'],
    confirmationDetails: ['', Validators.maxLength(2000)],
    removeFile: [false],
  });

  constructor() {
    effect(() => {
      const initial = this.initial();
      const booking = initial?.booking;
      this.showBooking.set(!!booking || this.bookingMode());
      this.attachment.set(null);
      this.fileError.set('');
      this.form.reset(
        initial
          ? {
              ...blankStop,
              ...initial,
              bookingNumber: booking?.bookingNumber ?? '',
              provider: booking?.provider ?? '',
              price: booking?.price ?? 0,
              currency: booking?.currency ?? 'EUR',
              bookingStatus:
                this.statuses.find((status) => status.id === booking?.status.toLowerCase())?.id ??
                'pending',
              confirmationDetails: booking?.confirmationDetails ?? '',
              description: initial.description ?? '',
              address: initial.address ?? '',
              startDateTime: this.localDateTime(initial.startDateTime),
              endDateTime: this.localDateTime(initial.endDateTime),
            }
          : blankStop,
      );
    });
  }

  protected async attach(input: HTMLInputElement) {
    this.attachment.set(null);
    this.fileError.set('');
    const file = input.files?.[0];
    if (!file) return;
    this.reading.set(true);
    try {
      this.attachment.set(await readAttachment(file));
      this.form.controls.removeFile.setValue(false);
    } catch (error) {
      this.fileError.set((error as Error).message);
      input.value = '';
    } finally {
      this.reading.set(false);
    }
  }

  protected addressLabel(type: number) {
    switch (type) {
      case 1:
        return 'Адреса вокзалу, станції або аеропорту';
      case 2:
        return 'Адреса проживання';
      case 3:
        return 'Місце посадки';
      case 5:
        return 'Адреса ресторану';
      default:
        return 'Адреса або місце зустрічі';
    }
  }

  protected save() {
    this.form.markAllAsTouched();
    const {
      bookingNumber,
      provider,
      price,
      currency,
      bookingStatus,
      confirmationDetails,
      removeFile,
      ...data
    } = this.form.getRawValue();
    if (
      this.pending() ||
      this.reading() ||
      (this.showBooking() && !!this.fileError()) ||
      (this.showBooking() && (!bookingNumber.trim() || !provider.trim() || price == null)) ||
      this.form.invalid ||
      !data.title.trim() ||
      Date.parse(data.endDateTime) < Date.parse(data.startDateTime) ||
      (data.latitude === null) !== (data.longitude === null)
    )
      return;
    this.saved.emit({
      ...data,
      title: data.title.trim(),
      address: data.address.trim() || null,
      description: data.description.trim() || null,
      booking: this.showBooking()
        ? {
            bookingId: this.initial()?.booking?.bookingId,
            bookingNumber,
            provider,
            price,
            currency,
            status: bookingStatus,
            confirmationDetails: confirmationDetails.trim() || null,
            removeFile,
            ...this.attachment(),
          }
        : undefined,
    });
  }

  protected dateOrderInvalid() {
    const { startDateTime, endDateTime } = this.form.getRawValue();
    return Date.parse(endDateTime) < Date.parse(startDateTime);
  }

  protected incompleteCoordinates() {
    const { latitude, longitude } = this.form.getRawValue();
    return (latitude === null) !== (longitude === null);
  }

  private localDateTime(value: string) {
    return value.replace(/(?:Z|[+-]\d{2}:\d{2})$/, '');
  }
}
