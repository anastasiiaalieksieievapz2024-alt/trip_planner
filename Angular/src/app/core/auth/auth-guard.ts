import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthSession } from './auth-session';

type TripPermission = 'read:trips' | 'create:trips' | 'read:routes' | 'create:routes';

export function requireTripPermissions(...required: TripPermission[]) {
  return ((_route, state) => {
    const router = inject(Router);
    return inject(AuthSession).token().pipe(
      map((token) => {
        if (!token) {
          return router.createUrlTree(['/sign-in'], { queryParams: { returnTo: state.url } });
        }
        const permissions = permissionsFrom(token);
        return required.every((permission) => permissions.has(permission))
          ? true
          : router.createUrlTree(['/access-denied']);
      }),
    );
  }) satisfies CanActivateFn;
}

export const authGuard = requireTripPermissions('read:trips');

export function permissionsFrom(token: string): Set<string> {
  const payload = token.split('.')[1];
  if (!payload) {
    return new Set();
  }

  try {
    // The API validates the signed token. These claims only inform client navigation.
    const binary = atob(payload.replace(/-/g, '+').replace(/_/g, '/'));
    const json = new TextDecoder().decode(Uint8Array.from(binary, (char) => char.charCodeAt(0)));
    const claims: { permissions?: unknown; scope?: unknown } = JSON.parse(json);
    const permissions: unknown[] = Array.isArray(claims.permissions) ? claims.permissions : [];
    const scopes = typeof claims.scope === 'string' ? claims.scope.split(/\s+/) : [];
    return new Set([...permissions.filter((item) => typeof item === 'string'), ...scopes]);
  } catch {
    return new Set();
  }
}
