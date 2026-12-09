import { ComponentFixture, TestBed } from '@angular/core/testing';
import { StopForm } from '../../app/features/trips/trip-itinerary/stop-form';

describe('StopForm — форма події та бронювання', () => {
  let fixture: ComponentFixture<StopForm>;
  let form: HTMLFormElement;

  beforeEach(() => {
    fixture = TestBed.createComponent(StopForm);
    fixture.detectChanges();
    form = fixture.nativeElement.querySelector('form')!;
  });

  function setField(name: string, value: string) {
    const field = form.querySelector<HTMLInputElement>(`[formControlName="${name}"]`)!;
    field.value = value;
    // Angular оновлює значення FormControl після події input.
    field.dispatchEvent(new Event('input', { bubbles: true }));
  }

  function submit() {
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    fixture.detectChanges();
  }

  function fillEvent() {
    setField('title', '  Поїзд до Львова  ');
    setField('startDateTime', '2027-06-01T10:00');
    setField('endDateTime', '2027-06-01T12:00');
  }

  it('відхиляє час завершення, якщо він раніше часу початку', () => {
    const saved = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    setField('title', 'Відвідування музею');
    setField('startDateTime', '2027-06-01T12:00');
    setField('endDateTime', '2027-06-01T11:00');

    submit();

    expect(saved).not.toHaveBeenCalled();
    expect(form.querySelector('[role="alert"]')?.textContent).toContain('раніше');
  });

  it('передає заповнені дані бронювання разом із подією маршруту', () => {
    fixture.componentRef.setInput('bookingMode', true);
    fixture.detectChanges();
    const saved = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fillEvent();
    setField('bookingNumber', 'RAIL-123');
    setField('provider', 'Укрзалізниця');
    setField('price', '420');

    submit();

    expect(saved).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({
      title: 'Поїзд до Львова',
      startDateTime: '2027-06-01T10:00',
      endDateTime: '2027-06-01T12:00',
      booking: expect.objectContaining({
        bookingNumber: 'RAIL-123',
        provider: 'Укрзалізниця',
        price: 420,
        currency: 'EUR',
        status: 'pending',
      }),
    }));
  });

  it('вимагає обидві координати й передає їх як числа', () => {
    const saved = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fillEvent();
    setField('latitude', '49.84');

    submit();

    expect(saved).not.toHaveBeenCalled();
    expect(form.querySelector('[role="alert"]')?.textContent).toContain('широту й довготу разом');

    setField('longitude', '24.03');
    submit();

    expect(saved).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({
      latitude: 49.84,
      longitude: 24.03,
    }));
  });

  it.each([
    { field: 'bookingNumber', label: 'номера підтвердження' },
    { field: 'provider', label: 'постачальника' },
  ])('блокує бронювання без $label', ({ field }) => {
    fixture.componentRef.setInput('bookingMode', true);
    fixture.detectChanges();
    const saved = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fillEvent();
    setField('bookingNumber', 'RAIL-123');
    setField('provider', 'Укрзалізниця');
    setField(field, '');

    submit();

    expect(saved).not.toHaveBeenCalled();
    expect(form.querySelector(`[formControlName="${field}"]`)?.classList.contains('ng-touched'))
      .toBe(true);
  });

  it('блокує повторне надсилання, поки триває збереження', () => {
    const saved = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fillEvent();
    submit();

    fixture.componentRef.setInput('pending', true);
    fixture.detectChanges();
    expect(form.querySelector<HTMLButtonElement>('[type="submit"]')?.disabled).toBe(true);
    // Програмне надсилання перевіряє, що сам обробник також блокує повторну дію.
    submit();

    expect(saved).toHaveBeenCalledTimes(1);
  });
});
