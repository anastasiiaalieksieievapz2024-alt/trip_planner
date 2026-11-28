import { AbstractControl, ValidationErrors } from '@angular/forms';

export function nonBlank(control: AbstractControl): ValidationErrors | null {
  const value: unknown = control.value;
  return typeof value === 'string' && value.length > 0 && !value.trim() ? { blank: true } : null;
}

export function tripDateRange(group: AbstractControl): ValidationErrors | null {
  const start: unknown = group.get('startDate')?.value;
  const end: unknown = group.get('endDate')?.value;
  return typeof start === 'string' && typeof end === 'string' && start && end && end < start
    ? { dateRange: true }
    : null;
}
