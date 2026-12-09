import { inject, Injector, Service } from '@angular/core';
import { AuthService } from '@auth0/auth0-angular';
import { catchError, of, switchMap, take } from 'rxjs';
import { auth0Configured } from './auth.config';

@Service()
export class AuthSession {
  private readonly injector = inject(Injector);
  private readonly auth = auth0Configured ? this.injector.get(AuthService) : null;

  readonly user$ = this.auth?.user$ ?? of(null);

  readonly configured = auth0Configured;
  readonly isAuthenticated$ = this.auth?.isAuthenticated$ ?? of(false);

  token() {
    const auth = this.auth;
    if (!auth) {
      return of(null);
    }

    return auth.isAuthenticated$.pipe(
      take(1),
      switchMap((authenticated) => (authenticated ? auth.getAccessTokenSilently() : of(null))),
      catchError(() => of(null)),
    );
  }

  signIn(target: string) {
    return this.auth?.loginWithRedirect({ appState: { target } }) ?? of(undefined);
  }

  signOut() {
    return (
      this.auth?.logout({ logoutParams: { returnTo: window.location.origin } }) ?? of(undefined)
    );
  }
}
