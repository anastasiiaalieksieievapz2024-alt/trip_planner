import { AsyncPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { Router, RouterOutlet } from '@angular/router';
import { AuthSession } from '../auth/auth-session';

@Component({
  selector: 'app-shell',
  imports: [AsyncPipe, RouterOutlet],
  templateUrl: './app-shell.html',
})
export class AppShell {
  protected readonly session = inject(AuthSession);
  protected readonly currentNavigation = inject(Router).currentNavigation;

  protected signOut() {
    this.session.signOut().subscribe();
  }
}
