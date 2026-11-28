import { formatDate } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';

@Pipe({
  name: 'tripDateRange',
})
export class TripDateRangePipe implements PipeTransform {
  transform(startDate: string, endDate: string): string {
    const start = formatDate(startDate, 'dd.MM.yyyy', 'en-US', 'UTC');
    const end = formatDate(endDate, 'dd.MM.yyyy', 'en-US', 'UTC');
    return start === end ? start : `${start} – ${end}`;
  }
}
