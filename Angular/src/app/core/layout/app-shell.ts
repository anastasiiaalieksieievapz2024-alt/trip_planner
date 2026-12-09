import { afterNextRender, Component, computed, DestroyRef, DOCUMENT, ElementRef, inject, Injector, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { AuthSession } from '../auth/auth-session';
import { initials } from '../../features/trips/travel-ui';
import { AppSidebar } from './app-sidebar';
import { ActionDialog } from '../../shared/action-dialog';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, AppSidebar, ActionDialog],
  templateUrl: './app-shell.html',
  styleUrl: './app-shell.css',
})
export class AppShell {
  private readonly session = inject(AuthSession);
  private readonly router = inject(Router);
  private readonly main = viewChild.required<ElementRef<HTMLElement>>('mainContent');
  protected readonly currentNavigation = this.router.currentNavigation;
  protected readonly signedIn = toSignal(this.session.isAuthenticated$, { initialValue: false });
  protected readonly user = toSignal(this.session.user$, { initialValue: null });
  protected readonly initials = initials;
  protected readonly profileOpen = signal(false);
  protected readonly sidebarOpen = signal(false);
  protected readonly showSidebar = computed(() => {
    if (!this.router.lastSuccessfulNavigation()) return false;
    const mode = this.router.routerState.snapshot.root.firstChild?.data['mode'];
    if (mode === 'sign-in') return false;
    return this.signedIn() || (mode !== 'denied' && mode !== 'not-found');
  });

  constructor() {
    const destroyRef = inject(DestroyRef);
    const injector = inject(Injector);
    const doc = inject(DOCUMENT);
    const mobile = doc.defaultView?.matchMedia?.('(max-width: 48rem)');
    if (mobile) {
      const closeOnDesktop = (event: MediaQueryListEvent) => {
        if (event.matches || !this.sidebarOpen()) return;
        this.sidebarOpen.set(false);
        afterNextRender(() => {
          doc.querySelector<HTMLElement>('.sidebar [aria-current="page"], .sidebar .brand')?.focus();
        }, { injector });
      };
      mobile.addEventListener('change', closeOnDesktop);
      destroyRef.onDestroy(() => mobile.removeEventListener('change', closeOnDesktop));
    }

    let previousPath: string | undefined;
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      takeUntilDestroyed(),
    ).subscribe(({ urlAfterRedirects }) => {
      const path = urlAfterRedirects.split(/[?#]/, 1)[0];
      const changingPage = previousPath !== undefined && previousPath !== path;
      previousPath = path;
      if (!changingPage) return;
      this.sidebarOpen.set(false);
      this.profileOpen.set(false);
      afterNextRender(() => {
        const main = this.main().nativeElement;
        if (!main.querySelector('dialog')) main.focus();
      }, { injector });
    });
  }

  protected skipToMain(event: Event, content: HTMLElement) {
    event.preventDefault();
    content.focus();
  }

  protected signOut() {
    this.session.signOut().subscribe();
  }

  protected closeProfile(button: HTMLButtonElement) {
    if (!this.profileOpen()) return;
    this.profileOpen.set(false);
    button.focus();
  }
}
