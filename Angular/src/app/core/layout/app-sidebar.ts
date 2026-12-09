import { Component, computed, inject, input, output } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { tripCategory } from '../../features/trips/travel-ui';
import type { TripDetailsResult } from '../../features/trips/trip-resolver';

@Component({
  selector: 'app-sidebar',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <a class="brand" routerLink="/home" [attr.autofocus]="autofocusBrand() ? '' : null"
      (click)="chosen.emit()">
      <span class="brand-mark" aria-hidden="true">✈</span><strong>Trip Planner</strong>
    </a>
    <nav aria-label="Розділи планувальника">
      <a
        routerLink="/home"
        routerLinkActive="active"
        ariaCurrentWhenActive="page"
        (click)="chosen.emit()"
        ><span aria-hidden="true">⌂</span> Головна</a
      >
      <a
        routerLink="/trips"
        routerLinkActive="active"
        ariaCurrentWhenActive="page"
        (click)="chosen.emit()"
        ><span aria-hidden="true">▣</span> Мої подорожі</a
      >
      <a
        routerLink="/routes"
        routerLinkActive="active"
        ariaCurrentWhenActive="page"
        (click)="chosen.emit()"
        ><span aria-hidden="true">◇</span> Маршрути</a
      >
    </nav>
    @if (trip(); as current) {
      <section class="current-trip" aria-label="Поточна поїздка">
        <strong>{{ current.tripName }}</strong>
        <span>{{ current.destination }} · {{ categoryLabel(current.category) }}</span>
      </section>
    }
    @if (signedIn()) {
      <button class="sign-out" type="button" (click)="signOut.emit()">Вийти</button>
    }
  `,
  styles: `
    :host {
      display: flex;
      min-height: 100%;
      flex-direction: column;
      gap: 1.35rem;
    }
    .brand-mark {
      display: inline-grid;
      width: 2.15rem;
      height: 2.15rem;
      place-items: center;
      border-radius: 0.6rem;
      margin-inline-end: 0.55rem;
      background: #0a765a;
      color: white;
    }
    nav a {
      display: flex;
      align-items: center;
      gap: 0.65rem;
    }
    nav a span {
      font-size: 1.1rem;
    }
    .brand {
      margin: 0.3rem 0 0.65rem;
      font: 700 1.25rem var(--font-heading);
    }
    nav {
      display: grid;
      gap: 0.35rem;
    }
    a,
    .sign-out {
      justify-content: start;
      border-radius: 0.55rem;
      padding: 0.65rem 0.8rem;
      color: var(--color-text);
      font-weight: 600;
      text-decoration: none;
    }
    a.active,
    a:hover,
    .sign-out:hover {
      background: #e1f5ec;
      color: #075743;
    }
    a.active {
      box-shadow: inset 0.2rem 0 #0b8969;
    }
    a:focus-visible,
    .sign-out:focus-visible {
      outline-color: var(--color-rust);
    }
    .sign-out {
      align-self: flex-start;
      margin-top: auto;
      background: transparent;
      border: 1px solid var(--color-stone);
    }
    .current-trip {
      display: grid;
      gap: 0.35rem;
      padding: 0.75rem 0;
      border-top: 1px solid var(--color-primary);
      overflow-wrap: anywhere;
    }
    .current-trip span {
      font-size: 0.85rem;
      color: var(--color-text-muted);
    }
  `,
})
export class AppSidebar {
  readonly signedIn = input(false);
  readonly autofocusBrand = input(false);
  readonly chosen = output<void>();
  readonly signOut = output<void>();
  private readonly router = inject(Router);
  protected readonly categoryLabel = tripCategory;
  protected readonly trip = computed(() => {
    this.router.lastSuccessfulNavigation();
    const result: TripDetailsResult | undefined =
      this.router.routerState.snapshot.root.firstChild?.data['result'];
    return result?.status === 'loaded' ? result.trip : null;
  });
}
