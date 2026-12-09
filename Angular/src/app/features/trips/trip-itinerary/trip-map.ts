import { DecimalPipe } from '@angular/common';
import {
  afterNextRender,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import type { LayerGroup, Map as LeafletMap, Marker } from 'leaflet';
import { bookingLabel, eventCategory, transportModes } from '../travel-ui';
import { estimateSegments, getStreetRoutes, MapSegment } from './map-routing';
import { MapStop } from './map-stops';

type Leaflet = typeof import('leaflet');

@Component({
  selector: 'app-trip-map',
  imports: [DecimalPipe],
  templateUrl: './trip-map.html',
  styleUrl: './trip-map.css',
})
export class TripMap {
  readonly stops = input.required<readonly MapStop[]>();
  readonly selected = input<number | null>(null);
  readonly coverUrl = input('');
  readonly stopSelected = output<number>();

  private readonly container = viewChild.required<ElementRef<HTMLDivElement>>('container');
  private readonly panel = viewChild.required<ElementRef<HTMLElement>>('panel');
  private readonly expandButton = viewChild.required<ElementRef<HTMLButtonElement>>('expandButton');
  private readonly mapState = signal<{
    leaflet: Leaflet;
    map: LeafletMap;
    pins: LayerGroup;
    paths: LayerGroup;
  } | null>(null);
  private readonly markers = new Map<number, Marker>();
  private readonly destroyRef = inject(DestroyRef);
  private readonly estimates = computed(() => estimateSegments(this.stops()));
  private readonly resolved = signal<MapSegment[] | null>(null);
  private routing?: AbortController;
  protected readonly segments = computed(() => this.resolved() ?? this.estimates());
  protected readonly canRoute = computed(() =>
    this.estimates().some(
      (segment) => ['walk', 'car'].includes(segment.mode) && segment.distance > 0,
    ),
  );
  protected readonly distance = computed(
    () => this.segments().reduce((total, segment) => total + segment.distance, 0) / 1000,
  );
  protected readonly minutes = computed(() =>
    Math.round(this.segments().reduce((total, segment) => total + segment.seconds, 0) / 60),
  );
  protected readonly busy = signal(false);
  protected readonly routeMessage = signal('');
  protected readonly mapError = signal(false);
  protected readonly tilesUnavailable = signal(false);
  protected readonly expanded = signal(false);

  constructor() {
    afterNextRender(() => void this.initialize());
    this.destroyRef.onDestroy(() => this.routing?.abort());

    effect(() => {
      this.stops();
      this.routing?.abort();
      this.resolved.set(null);
      this.routeMessage.set('');
      this.busy.set(false);
    });

    effect(() => {
      const state = this.mapState();
      const stops = this.stops();
      const cover = this.coverUrl();
      if (!state || !stops.length) return;
      const { leaflet, map, pins } = state;
      pins.clearLayers();
      this.markers.clear();
      const positions = stops.map(({ latitude, longitude }) => leaflet.latLng(latitude, longitude));
      const grouped = new Map<string, number[]>();
      positions.forEach((position, index) => {
        const coordinate = position.toString();
        const siblings = grouped.get(coordinate) ?? [];
        siblings.push(index);
        grouped.set(coordinate, siblings);
      });
      stops.forEach((stop, index) => {
        const siblings = grouped.get(positions[index].toString()) ?? [index];
        const angle = (2 * Math.PI * siblings.indexOf(index)) / siblings.length;
        const radius = siblings.length > 1 ? 20 : 0;
        const dx = Math.cos(angle) * radius;
        const dy = Math.sin(angle) * radius;
        const category = eventCategory(stop.event?.type ?? '');
        const icon =
          transportModes.find((mode) => mode.id === stop.event?.transportMode)?.icon ??
          category.icon;
        const marker = leaflet.marker(positions[index], {
          title: stop.title,
          icon: leaflet.divIcon({
            className: `trip-map-marker pin-${category.color}`,
            html: `<span aria-hidden="true">${icon}</span><b>${stop.number}</b>`,
            iconSize: [37, 32],
            iconAnchor: [18 - dx, 16 - dy],
            popupAnchor: [dx, dy - 12],
          }),
        });
        marker
          .bindPopup(this.popup(map.getContainer().ownerDocument, stop, cover))
          .on('add', () =>
            marker
              .getElement()
              ?.setAttribute('aria-label', `Зупинка ${stop.number}. ${stop.title}`),
          )
          .on('click', () => this.stopSelected.emit(stop.itemId))
          .addTo(pins);
        this.markers.set(stop.itemId, marker);
      });
      map.fitBounds(leaflet.latLngBounds(positions), {
        padding: [28, 28],
        maxZoom: 14,
        animate: false,
      });
    });

    effect(() => {
      const state = this.mapState();
      const segments = this.segments();
      if (!state) return;
      state.paths.clearLayers();
      const colors: Record<string, string> = {
        flight: '#325fa6',
        sea: '#00809c',
        rail: '#7c40a8',
        metro: '#7c40a8',
      };
      for (const segment of segments) {
        state.leaflet
          .polyline(segment.points, {
            color: colors[segment.mode] ?? '#077a5e',
            weight: 4,
            opacity: 0.8,
            dashArray: segment.routed ? undefined : '6 8',
          })
          .addTo(state.paths);
      }
    });

    effect(() => {
      const state = this.mapState();
      const selected = this.selected();
      this.stops();
      const marker = selected === null ? null : this.markers.get(selected);
      this.markers.forEach((pin) => pin.setZIndexOffset(pin === marker ? 1000 : 0));
      if (state && marker) {
        state.map.panTo(marker.getLatLng(), { animate: false });
        marker.openPopup();
      }
    });
  }

  protected async calculate() {
    if (this.busy()) return;
    const controller = new AbortController();
    this.routing?.abort();
    this.routing = controller;
    this.busy.set(true);
    this.routeMessage.set('');
    const segments = await getStreetRoutes(this.estimates(), controller.signal);
    if (controller.signal.aborted) return;
    this.resolved.set(segments);
    this.busy.set(false);
    this.routeMessage.set(
      segments.some((segment) => segment.routed)
        ? 'Пунктиром позначено схематичні сегменти.'
        : 'Маршрутизація тимчасово недоступна. Показано орієнтовні відстані.',
    );
  }

  protected async toggleFullscreen() {
    const panel = this.panel().nativeElement;
    const doc = panel.ownerDocument;
    if (doc.fullscreenElement === panel) {
      await doc.exitFullscreen();
    } else if (this.expanded()) {
      this.expanded.set(false);
      this.expandButton().nativeElement.focus();
    } else if (doc.fullscreenEnabled && panel.requestFullscreen && this.mapState()) {
      try {
        await panel.requestFullscreen();
      } catch {
        this.expanded.set(true);
      }
    } else {
      this.expanded.set(true);
    }
  }

  private popup(doc: Document, stop: MapStop, cover: string) {
    const root = doc.createElement('div');
    root.className = 'map-popup';
    if (cover) {
      const img = doc.createElement('img');
      img.src = cover;
      img.alt = '';
      root.append(img);
    }
    const heading = doc.createElement('strong');
    heading.textContent = `${stop.number}. ${stop.title}`;
    root.append(heading);
    const event = stop.event;
    if (event) {
      const time = event.startDateTime.slice(11, 16);
      const mode = transportModes.find((option) => option.id === event.transportMode)?.label;
      for (const line of [
        event.address,
        `${time} · ${mode ?? eventCategory(event.type).label}`,
        ...(event.bookings ?? []).map(
          (booking) =>
            `${booking.bookingNumber} · ${bookingLabel(booking.status)} · ${booking.price} ${booking.currency ?? ''}`,
        ),
      ]) {
        if (!line) continue;
        const text = doc.createElement('span');
        text.textContent = line;
        root.append(text);
      }
    }
    return root;
  }

  private async initialize() {
    try {
      const leaflet = await import('leaflet/dist/leaflet-src.esm.js');
      if (this.destroyRef.destroyed) return;
      const map = leaflet.map(this.container().nativeElement, { scrollWheelZoom: false });
      const panel = this.panel().nativeElement;
      const doc = panel.ownerDocument;
      const fullscreenChanged = () => {
        const wasExpanded = this.expanded();
        const fullscreen = doc.fullscreenElement === panel;
        this.expanded.set(fullscreen);
        if (wasExpanded && !fullscreen) this.expandButton().nativeElement.focus();
      };
      doc.addEventListener('fullscreenchange', fullscreenChanged);
      this.destroyRef.onDestroy(() => {
        doc.removeEventListener('fullscreenchange', fullscreenChanged);
        map.remove();
      });
      leaflet
        .tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
          maxZoom: 19,
          attribution:
            '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> · <a href="https://www.openstreetmap.org/fixthemap">Виправити карту</a> · <a href="https://routing.openstreetmap.de/about.html">FOSSGIS / OSRM</a>',
        })
        .on('tileerror', () => this.tilesUnavailable.set(true))
        .on('tileload', () => this.tilesUnavailable.set(false))
        .addTo(map);
      this.mapState.set({
        leaflet,
        map,
        paths: leaflet.layerGroup().addTo(map),
        pins: leaflet.layerGroup().addTo(map),
      });
      if (typeof ResizeObserver !== 'undefined') {
        const observer = new ResizeObserver(() => map.invalidateSize({ pan: false }));
        observer.observe(map.getContainer());
        this.destroyRef.onDestroy(() => observer.disconnect());
      }
    } catch {
      if (!this.destroyRef.destroyed) this.mapError.set(true);
    }
  }
}
