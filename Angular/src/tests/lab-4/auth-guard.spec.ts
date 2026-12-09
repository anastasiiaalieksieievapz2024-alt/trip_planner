import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { requireTripPermissions } from '../../app/core/auth/auth-guard';
import { AuthSession } from '../../app/core/auth/auth-session';

@Component({ template: '' })
class TestPage {}

describe('requireTripPermissions — доступ до маршруту', () => {
  let token: string | null;
  let router: Router;

  beforeEach(() => {
    token = null;
    TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: 'trips/new',
            component: TestPage,
            canActivate: [requireTripPermissions('read:trips', 'create:trips', 'read:routes')],
          },
          { path: 'sign-in', component: TestPage },
          { path: 'access-denied', component: TestPage },
        ]),
        // Підставляємо стан сеансу, щоб тестувати навігацію без входу в Auth0.
        { provide: AuthSession, useValue: { token: () => of(token) } },
      ],
    });
    router = TestBed.inject(Router);
  });

  function accessToken(permissions: string[], scope = '') {
    // Для перевірки дозволів у guard достатньо тестових даних у форматі Base64URL.
    const claims = btoa(JSON.stringify({ permissions, scope }))
      .replaceAll('+', '-')
      .replaceAll('/', '_')
      .replace(/=+$/, '');
    return `test.${claims}.signature`;
  }

  it('перенаправляє гостя на вхід і зберігає початкову адресу', async () => {
    const target = '/trips/new?from=routes';
    await router.navigateByUrl(target);

    const redirect = router.parseUrl(router.url);
    expect(redirect.root.children['primary'].segments[0].path).toBe('sign-in');
    expect(redirect.queryParams['returnTo']).toBe(target);
  });

  it('відмовляє користувачу без дозволу на створення подорожей', async () => {
    token = accessToken(['read:trips', 'read:routes']);
    await router.navigateByUrl('/trips/new');

    expect(router.url).toBe('/access-denied');
  });

  it('дозволяє перехід, коли permissions і scope разом містять усі потрібні дозволи', async () => {
    token = accessToken(['read:trips', 'create:trips'], 'read:routes');
    await router.navigateByUrl('/trips/new');

    expect(router.url).toBe('/trips/new');
  });

  it('не зараховує дозвіл зі схожою назвою', async () => {
    token = accessToken(['read:trips', 'read:routes'], 'create:trips:other');
    await router.navigateByUrl('/trips/new');

    expect(router.url).toBe('/access-denied');
  });

  it('коректно відмовляє в доступі, якщо дані токена пошкоджені', async () => {
    token = 'test.not-json.signature';
    await router.navigateByUrl('/trips/new');

    expect(router.url).toBe('/access-denied');
  });
});
