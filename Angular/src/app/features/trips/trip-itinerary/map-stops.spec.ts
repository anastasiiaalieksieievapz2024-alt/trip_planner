import { ItineraryItem } from '../trips';
import { buildMapStops } from './map-stops';

describe('buildMapStops', () => {
  it('keeps chronological numbering, including zero-valued coordinates', () => {
    const base = {
      type: 'Музей',
      startDateTime: '2026-11-30T10:00:00',
      endDateTime: '2026-11-30T11:00:00',
      address: null,
    };
    const stops: ItineraryItem[] = [
      { ...base, itemId: 9, title: 'Перша точка', latitude: 0, longitude: 24 },
      { ...base, itemId: 4, title: 'Без координат', latitude: null, longitude: null },
      { ...base, itemId: 2, title: 'Третя точка', latitude: 49, longitude: 0 },
      { ...base, itemId: 3, title: 'За межами карти', latitude: 91, longitude: 24 },
    ];

    expect(buildMapStops(stops)).toEqual([
      { itemId: 9, title: 'Перша точка', number: 1, latitude: 0, longitude: 24 },
      { itemId: 2, title: 'Третя точка', number: 3, latitude: 49, longitude: 0 },
    ]);
  });
});
