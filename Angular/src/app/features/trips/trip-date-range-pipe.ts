import { formatDate } from '@angular/common';
import { Pipe, PipeTransform } from '@angular/core';

@Pipe({
  name: 'tripDateRange',
})
export class TripDateRangePipe implements PipeTransform {
  transform(startDate: string, endDate: string): string {
    const start = formatDate(`${startDate}T00:00:00Z`, 'dd.MM.yyyy', 'en-US', 'UTC');
    const end = formatDate(`${endDate}T00:00:00Z`, 'dd.MM.yyyy', 'en-US', 'UTC');
    return start === end ? start : `${start} – ${end}`;
  }
}
