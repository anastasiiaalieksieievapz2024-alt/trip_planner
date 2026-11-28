import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { App } from './app';
import { appConfig } from './app.config';
import { AuthSession } from './core/auth/auth-session';

describe('App', () => {
  let token: string | null;

  beforeEach(async () => {
    token = accessToken('read:trips', 'create:trips', 'read:routes');
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        ...appConfig.providers,
        provideHttpClientTesting(),
        {
          provide: AuthSession,
          useValue: {
            configured: false,
            isAuthenticated$: of(false),
            token: () => of(token),
          },
        },
      ],
    })
      .compileComponents();
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should open the trips page from the root URL', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');
    await fixture.whenStable();
    fixture.detectChanges();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(router.url).toBe('/trips');
    expect(compiled.querySelector('main h1')?.textContent).toBe('Поїздки');
    expect(compiled.querySelector('app-trip-list h2')?.textContent).toBe('Список поїздок');
    expect(compiled.querySelector('app-trip-list a')?.getAttribute('href')).toBe('/trips/new');
  });

  it.each([
    ['/trips/new', 'Нова поїздка'],
    ['/trips/abc', 'Деталі поїздки', 'Некоректний ідентифікатор поїздки.'],
    ['/trips/0/edit', 'Редагування поїздки', 'Некоректний ідентифікатор поїздки.'],
  ])(
    'should render the correct page for %s',
    async (url: string, heading: string, description?: string) => {
      const fixture = TestBed.createComponent(App);
      fixture.detectChanges();
      await TestBed.inject(Router).navigateByUrl(url);
      await fixture.whenStable();
      fixture.detectChanges();

      const main = (fixture.nativeElement as HTMLElement).querySelector('main');
      expect(main?.querySelector('h1')?.textContent).toBe(heading);
      if (description) {
        expect(main?.textContent).toContain(description);
      }
    },
  );

  it('redirects guests to sign-in and preserves the requested route', async () => {
    token = null;
    const router = TestBed.inject(Router);
    const navigation = await router.navigateByUrl('/trips/12');
    expect(navigation).toBe(true);
    expect(router.url).toBe('/sign-in?returnTo=%2Ftrips%2F12');
  });

  it('allows a reader to open the list but blocks access to the new trip form', async () => {
    token = accessToken('read:trips', 'read:routes');
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/trips');
    expect(router.url).toBe('/trips');
    await router.navigateByUrl('/trips/new');
    expect(router.url).toBe('/access-denied');
  });

  it.each([
    ['Owner', 5, '/trips/12/edit'],
    ['Participant', 9, '/access-denied'],
  ])('checks trip ownership for %s', async (_role, plannerUserId, expectedUrl) => {
    token = accessToken('read:trips');
    const router = TestBed.inject(Router);
    const http = TestBed.inject(HttpTestingController);
    const navigation = router.navigateByUrl('/trips/12/edit');
    const account = await vi.waitFor(() => http.expectOne('/api/test/protected'));
    account.flush({ plannerUserId });
    const members = await vi.waitFor(() =>
      http.expectOne('/api/trips/12/members?role=Owner&pageSize=1'),
    );
    members.flush({ items: [{ userId: 5, role: 'Owner' }] });
    await navigation;

    expect(router.url).toBe(expectedUrl);
  });

  it('waits for the details request and renders the resolved trip', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    const http = TestBed.inject(HttpTestingController);
    const navigation = router.navigateByUrl('/trips/12');
    const request = await vi.waitFor(() => http.expectOne('/api/trips/12'));
    expect(router.url).toBe('/');
    expect(request.request.method).toBe('GET');
    expect(request.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
    request.flush({
      tripId: 12,
      tripName: 'Подорож до Львова',
      destination: 'Львів',
      startDate: '2026-11-28',
      endDate: '2026-11-30',
      description: null,
    });
    await navigation;
    fixture.detectChanges();

    const main = (fixture.nativeElement as HTMLElement).querySelector('main');
    expect(main?.textContent).toContain('Подорож до Львова');
    expect(main?.textContent).toContain('28.11.2026 – 30.11.2026');
    expect(main?.querySelector('a')?.getAttribute('href')).toBe('/trips/12/edit');
  });

  it('displays the not-found state when the details request returns 404', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const navigation = TestBed.inject(Router).navigateByUrl('/trips/42');
    const request = await vi.waitFor(() => http.expectOne('/api/trips/42'));
    request.flush(null, { status: 404, statusText: 'Not Found' });
    await navigation;
    fixture.detectChanges();

    const main = (fixture.nativeElement as HTMLElement).querySelector('main');
    expect(main?.textContent).toContain('Поїздку не знайдено або вона вам недоступна.');
  });
});

function accessToken(...permissions: string[]): string {
  const claims = btoa(JSON.stringify({ permissions })).replace(/=+$/, '');
  return `header.${claims}.signature`;
}
