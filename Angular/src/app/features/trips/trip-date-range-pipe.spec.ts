import { TripDateRangePipe } from './trip-date-range-pipe';

describe('TripDateRangePipe', () => {
  const pipe = new TripDateRangePipe();

  it('formats both calendar dates across a year boundary', () => {
    expect(pipe.transform('2026-12-31', '2027-01-02')).toBe('31.12.2026 – 02.01.2027');
  });

  it('shows a single date for a one-day trip', () => {
    expect(pipe.transform('2026-11-28', '2026-11-28')).toBe('28.11.2026');
  });
});
