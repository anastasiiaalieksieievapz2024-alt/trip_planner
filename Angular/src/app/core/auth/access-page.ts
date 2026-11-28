import { Component, inject, input, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { AuthSession } from './auth-session';

@Component({
  selector: 'app-access-page',
  imports: [RouterLink],
  templateUrl: './access-page.html',
})
export class AccessPage {
  readonly mode = input.required<'sign-in' | 'denied'>();
  protected readonly session = inject(AuthSession);
  protected readonly loginError = signal(false);

  private readonly route = inject(ActivatedRoute);

  protected signIn() {
    const target = this.route.snapshot.queryParamMap.get('returnTo');
    const returnTo = target && /^\/trips(?:\/|\?|$)/.test(target) ? target : '/trips';
    this.loginError.set(false);
    this.session.signIn(returnTo).subscribe({ error: () => this.loginError.set(true) });
  }
}
