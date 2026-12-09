import { ItineraryItem } from '../trips';

export interface MapStop {
  itemId: number;
  title: string;
  number: number;
  latitude: number;
  longitude: number;
  event?: ItineraryItem;
}

export function buildMapStops(items: readonly ItineraryItem[]): MapStop[] {
  return items.flatMap(({ itemId, title, latitude, longitude }, index) =>
    latitude !== null &&
    longitude !== null &&
    Number.isFinite(latitude) &&
    Number.isFinite(longitude) &&
    Math.abs(latitude) <= 90 &&
    Math.abs(longitude) <= 180
      ? [{ itemId, title, number: index + 1, latitude, longitude }]
      : [],
  );
}
