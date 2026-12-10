import type { LatLngTuple } from 'leaflet';
import { MapStop } from './map-stops';

export interface MapSegment {
  points: LatLngTuple[];
  mode: string;
  distance: number;
  seconds: number;
  routed: boolean;
}

const estimatedSpeeds: Record<string, number> = {
  walk: 4.5,
  car: 50,
  bus: 35,
  rail: 85,
  metro: 28,
  flight: 740,
  sea: 32,
};

function distanceBetween(a: MapStop, b: MapStop) {
  const rad = Math.PI / 180;
  const h =
    Math.sin(((b.latitude - a.latitude) * rad) / 2) ** 2 +
    Math.cos(a.latitude * rad) *
      Math.cos(b.latitude * rad) *
      Math.sin(((b.longitude - a.longitude) * rad) / 2) ** 2;
  return 12_742_000 * Math.asin(Math.min(1, Math.sqrt(h)));
}

export function estimateSegments(stops: readonly MapStop[]): MapSegment[] {
  return stops.slice(1).map((destination, index) => {
    const origin = stops[index];
    const mode =
      destination.event?.transportMode ||
      (destination.event?.type === 'Flight' ? 'flight' : '') ||
      origin.event?.transportMode ||
      '';
    const distance = distanceBetween(origin, destination);
    return {
      points: [
        [origin.latitude, origin.longitude],
        [destination.latitude, destination.longitude],
      ],
      mode,
      distance,
      seconds: (distance / 1000 / (estimatedSpeeds[mode] || 25)) * 3600,
      routed: false,
    };
  });
}

interface OsrmResponse {
  routes?: { distance: number; duration: number; geometry: { coordinates: [number, number][] } }[];
}

let nextRequestAt = 0;
const routeCache = new Map<string, MapSegment>();

export async function getStreetRoutes(segments: MapSegment[], signal: AbortSignal) {
  const resolved = [...segments];
  for (const [index, segment] of segments.entries()) {
    if (signal.aborted) break;
    if (!['walk', 'car'].includes(segment.mode) || !segment.distance) continue;
    const profile = segment.mode === 'walk' ? 'foot' : 'car';
    const coordinates = segment.points.map(([lat, lon]) => `${lon},${lat}`).join(';');
    const url = `https://routing.openstreetmap.de/routed-${profile}/route/v1/driving/${coordinates}?overview=full&geometries=geojson`;
    const cached = routeCache.get(url);
    if (cached) {
      resolved[index] = cached;
      continue;
    }

    const start = Math.max(Date.now(), nextRequestAt);
    nextRequestAt = start + 1100;
    await new Promise<void>((resolve) => setTimeout(resolve, start - Date.now()));
    if (signal.aborted) break;
    try {
      const response = await fetch(url, {
        signal: AbortSignal.any([signal, AbortSignal.timeout(9000)]),
      });
      if (!response.ok) continue;
      const { routes }: OsrmResponse = await response.json();
      const route = routes?.[0];
      if (!route?.geometry.coordinates?.length) continue;
      const result: MapSegment = {
        ...segment,
        points: route.geometry.coordinates.map(([lon, lat]) => [lat, lon]),
        distance: route.distance,
        seconds: route.duration,
        routed: true,
      };
      if (routeCache.size >= 100) routeCache.clear();
      routeCache.set(url, result);
      resolved[index] = result;
    } catch {
      // Якщо маршрут недоступний, зберігаємо орієнтовну геометрію ділянки.
    }
  }
  return resolved;
}
