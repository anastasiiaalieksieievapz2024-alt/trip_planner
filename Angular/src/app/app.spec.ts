import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { of } from 'rxjs';
import { App } from './app';
import { appConfig } from './app.config';
import { AuthSession } from './core/auth/auth-session';

const trip = {
  tripId: 12,
  tripName: 'Подорож до Львова',
  destination: 'Львів',
  startDate: '2026-11-28',
  endDate: '2026-11-30',
  description: null,
  tripCategoryId: 1,
  category: 'Міська подорож',
  isPublic: true,
  canManage: true,
  planningNotes: 'Збережені нотатки',
};
const category = { tripCategoryId: 1, name: trip.category };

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
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const request = await vi.waitFor(() => http.expectOne('/api/trips?page=1'));
    request.flush({ items: [trip], totalCount: 11, totalPages: 2 });
    await fixture.whenStable();
    fixture.detectChanges();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(router.url).toBe('/trips');
    expect(compiled.querySelector('main h1')?.textContent).toBe('Поїздки');
    expect(compiled.querySelector('app-trip-list h2')?.textContent).toBe('Список поїздок');
    expect(compiled.querySelector('app-trip-list a')?.getAttribute('href')).toBe('/trips/new');
    expect(compiled.querySelector('app-trip-list li a')?.getAttribute('href')).toBe('/trips/12');
    expect(compiled.querySelector('app-trip-list li')?.textContent).toContain(trip.category);

    const nextPage = compiled.querySelector<HTMLButtonElement>('app-trip-list nav button:last-child');
    nextPage?.click();
    fixture.detectChanges();
    const secondPage = await vi.waitFor(() => http.expectOne('/api/trips?page=2'));
    secondPage.flush({ items: [], totalCount: 11, totalPages: 2 });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(compiled.querySelector('app-trip-list [role="status"]')?.textContent).toContain(
      'Поїздок на цій сторінці немає.',
    );
  });

  it('renders list loading, error, empty and success through retries and filtering', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await TestBed.inject(Router).navigateByUrl('/trips');
    fixture.detectChanges();

    const http = TestBed.inject(HttpTestingController);
    const page = fixture.nativeElement as HTMLElement;
    const list = page.querySelector('app-trip-list')!;
    const first = await vi.waitFor(() => http.expectOne('/api/trips?page=1'));
    fixture.detectChanges();
    expect(list.querySelector('[role="status"]')?.textContent).toContain('Завантаження поїздок');
    first.flush(null, { status: 500, statusText: 'Internal Server Error' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(list.querySelector('[role="alert"]')?.textContent).toContain('Не вдалося завантажити');
    const retry = list.querySelector<HTMLButtonElement>('[role="alert"] + button')!;
    retry.click();
    fixture.detectChanges();
    const retried = await vi.waitFor(() => http.expectOne('/api/trips?page=1'));
    fixture.detectChanges();
    expect(list.querySelector('[role="status"]')?.textContent).toContain('Завантаження поїздок');
    retried.flush({ items: [], totalCount: 0, totalPages: 0 });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(list.querySelector('[role="status"]')?.textContent).toContain('Поїздок на цій сторінці немає.');
    expect(list.querySelector('[role="alert"]')).toBeNull();

    const form = list.querySelector<HTMLFormElement>('form[role="search"]')!;
    const input = form.querySelector<HTMLInputElement>('input')!;
    input.value = 'Львів';
    input.dispatchEvent(new Event('input'));
    submit(form);
    fixture.detectChanges();
    const search = await vi.waitFor(() =>
      http.expectOne((request) => request.url.startsWith('/api/trips?page=1&destination=')),
    );
    search.flush({ items: [trip], totalCount: 1, totalPages: 1 });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(list.querySelector('[role="status"]')?.textContent).toContain('Знайдено поїздок: 1');
    expect(list.querySelector('li')?.textContent).toContain(trip.tripName);
  });

  it('applies and clears a destination filter on page one', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    await TestBed.inject(Router).navigateByUrl('/trips');
    fixture.detectChanges();

    const http = TestBed.inject(HttpTestingController);
    (await vi.waitFor(() => http.expectOne('/api/trips?page=1'))).flush({
      items: [trip],
      totalCount: 11,
      totalPages: 2,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    page.querySelector<HTMLButtonElement>('app-trip-list nav button:last-child')!.click();
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne('/api/trips?page=2'))).flush({
      items: [],
      totalCount: 11,
      totalPages: 2,
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const form = page.querySelector<HTMLFormElement>('form[role="search"]')!;
    const field = form.querySelector<HTMLInputElement>('input')!;
    const destination = 'Львів & околиці';
    field.value = `  ${destination}  `;
    field.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    http.expectNone((request) => request.url.includes('destination='));

    submit(form);
    fixture.detectChanges();
    const filtered = await vi.waitFor(() =>
      http.expectOne((request) => {
        const url = new URL(request.url, 'http://localhost');
        return url.pathname === '/api/trips' && url.searchParams.get('destination') === destination;
      }),
    );
    expect(new URL(filtered.request.url, 'http://localhost').searchParams.get('page')).toBe('1');
    filtered.flush({ items: [], totalCount: 0, totalPages: 0 });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(page.querySelector('app-trip-list [role="status"]')?.textContent).toContain(destination);

    form.querySelector<HTMLButtonElement>('button[type="button"]')!.click();
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne('/api/trips?page=1'))).flush({
      items: [trip],
      totalCount: 11,
      totalPages: 2,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(field.value).toBe('');
    expect(page.querySelector('app-trip-list li')?.textContent).toContain(trip.tripName);
  });

  it.each([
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
    if (plannerUserId === 5) {
      const details = await vi.waitFor(() => http.expectOne('/api/trips/12'));
      details.flush(trip);
    }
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
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('app-shell > [role="status"]')?.textContent).toContain(
      'Завантаження сторінки',
    );
    expect(page.querySelector('main')?.getAttribute('aria-busy')).toBe('true');
    expect(router.url).toBe('/');
    expect(request.request.method).toBe('GET');
    expect(request.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
    request.flush(trip);
    await navigation;
    fixture.detectChanges();

    const main = page.querySelector('main');
    expect(main?.hasAttribute('aria-busy')).toBe(false);
    expect(main?.querySelector('app-page-heading h1')?.textContent).toBe('Деталі поїздки');
    expect(main?.textContent).toContain('Подорож до Львова');
    expect(main?.textContent).toContain('28.11.2026 – 30.11.2026');
    expect(main?.textContent).toContain(trip.category);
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

  it('creates a trip from the form with the selected category and route template', async () => {
    const { fixture, http, router, page, form } = await openCreateForm();
    expect(page.querySelector('app-page-heading h1')?.textContent).toBe('Нова поїздка');
    expect(form.ownerDocument.activeElement).toBe(form.querySelector('[formControlName="tripName"]'));
    expect(form.textContent).toContain('Шаблон подорожі');
    expect(form.textContent).not.toContain('Копія маршруту');
    fillCreateForm(form);
    submit(form);

    const create = await vi.waitFor(() =>
      http.expectOne({ method: 'POST', url: '/api/trips' }),
    );
    fixture.detectChanges();
    expect(form.getAttribute('aria-busy')).toBe('true');
    expect(page.querySelector('main [role="status"]')?.textContent).toContain('Збереження поїздки');
    expect(create.request.body).toMatchObject({ tripCategoryId: 1, routeId: 4, tripName: trip.tripName });
    expect(create.request.headers.get('Authorization')).toBe(`Bearer ${token}`);
    create.flush(trip, { status: 201, statusText: 'Created' });
    (await vi.waitFor(() => http.expectOne('/api/trips/12'))).flush(trip);
    await vi.waitFor(() => expect(router.url).toBe('/trips/12'));
    fixture.detectChanges();
    expect(page.textContent).toContain('Поїздку створено.');
  });

  it('rejects missing, blank, overlong and out-of-order form values without sending POST', async () => {
    const { fixture, http, form } = await openCreateForm();
    submit(form);
    fixture.detectChanges();

    expect(form.querySelector('#trip-name-error')?.textContent).toContain('Обов’язкове поле.');
    expect(form.querySelector('#trip-category-error')?.textContent).toContain('Виберіть категорію.');
    expect(form.querySelector('#trip-route-error')?.textContent).toContain('Виберіть шаблон маршруту.');

    fillCreateForm(form);
    setField(form, 'tripName', '   ');
    setField(form, 'destination', 'А'.repeat(201));
    setField(form, 'endDate', '2026-11-27');
    submit(form);
    fixture.detectChanges();

    expect(form.querySelector('#trip-name-error')?.textContent).toContain('Введіть текст');
    expect(form.querySelector('#trip-destination-error')?.textContent).toContain('200 символів');
    expect(form.querySelector('#trip-end-error')?.textContent).toContain('не раніше');
    http.expectNone({ method: 'POST', url: '/api/trips' });
  });

  it('shows the API date conflict separately and keeps the entered values', async () => {
    const { fixture, http, page, form, router } = await openCreateForm();
    fillCreateForm(form);
    submit(form);
    const request = await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/trips' }));
    expect(request.request.body).toMatchObject({ startDate: trip.startDate, endDate: trip.endDate });
    request.flush('Route points must fit within the trip dates.', {
      status: 400,
      statusText: 'Bad Request',
    });
    fixture.detectChanges();

    expect(page.querySelector('[aria-labelledby="server-validation-heading"]')?.textContent)
      .toContain('Route points must fit within the trip dates.');
    expect(router.url).toBe('/trips/new');
    expect(form.querySelector<HTMLInputElement>('[formControlName="tripName"]')?.value).toBe(trip.tripName);
    expect(form.querySelector('#trip-end-error')).toBeNull();

    setField(form, 'endDate', '2026-12-02');
    fixture.detectChanges();
    expect(page.querySelector('#server-validation-heading')).toBeNull();
  });

  it('updates a prefilled trip without losing its notes or visibility', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    const navigation = router.navigateByUrl('/trips/12/edit');
    (await vi.waitFor(() => http.expectOne('/api/test/protected'))).flush({ plannerUserId: 5 });
    (await vi.waitFor(() => http.expectOne('/api/trips/12/members?role=Owner&pageSize=1'))).flush({
      items: [{ userId: 5, role: 'Owner' }],
    });
    (await vi.waitFor(() => http.expectOne('/api/trips/12'))).flush(trip);
    await navigation;
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne('/api/trips/categories'))).flush([category]);
    await fixture.whenStable();
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    const form = page.querySelector('form')!;
    expect(page.querySelector('app-page-heading h1')?.textContent).toBe('Редагування поїздки');
    expect(form.ownerDocument.activeElement).not.toBe(form.querySelector('[formControlName="tripName"]'));
    expect(form.querySelector<HTMLInputElement>('[formControlName="tripName"]')?.value).toBe(trip.tripName);
    setField(form, 'tripName', 'Оновлена поїздка');
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

    const update = await vi.waitFor(() =>
      http.expectOne({ method: 'PUT', url: '/api/trips/12' }),
    );
    expect(update.request.body).toMatchObject({
      tripName: 'Оновлена поїздка',
      tripCategoryId: 1,
      planningNotes: trip.planningNotes,
      isPublic: true,
    });
    expect(update.request.body).not.toHaveProperty('routeId');
    const updated = { ...trip, tripName: 'Оновлена поїздка' };
    update.flush(updated);
    (await vi.waitFor(() => http.expectOne('/api/trips/12'))).flush(updated);
    await vi.waitFor(() => expect(router.url).toBe('/trips/12'));
    fixture.detectChanges();
    expect(page.textContent).toContain('Зміни збережено.');
  });

  it('deletes a trip after confirmation and handles the empty 204 response', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const navigation = TestBed.inject(Router).navigateByUrl('/trips/12');
    (await vi.waitFor(() => http.expectOne('/api/trips/12'))).flush(trip);
    await navigation;
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    page.querySelector<HTMLButtonElement>('main button')!.click();
    fixture.detectChanges();
    http.expectNone({ method: 'DELETE', url: '/api/trips/12' });
    expect(page.textContent).toContain('Підтвердити видалення');
    page.querySelector<HTMLButtonElement>('main button')!.click();
    const deletion = await vi.waitFor(() =>
      http.expectOne({ method: 'DELETE', url: '/api/trips/12' }),
    );
    deletion.flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(page.textContent).toContain('Поїздку видалено.');
  });
});

async function openCreateForm() {
  const fixture = TestBed.createComponent(App);
  fixture.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  const router = TestBed.inject(Router);
  await router.navigateByUrl('/trips/new');
  fixture.detectChanges();
  (await vi.waitFor(() => http.expectOne('/api/trips/categories'))).flush([category]);
  (await vi.waitFor(() => http.expectOne('/api/routes'))).flush([
    { routeId: 4, name: 'Шаблон подорожі', tripId: null },
    { routeId: 6, name: 'Копія маршруту', tripId: 99 },
  ]);
  await fixture.whenStable();
  fixture.detectChanges();
  const page = fixture.nativeElement as HTMLElement;
  return { fixture, http, router, page, form: page.querySelector('form')! };
}

function fillCreateForm(form: HTMLFormElement) {
  setField(form, 'tripName', trip.tripName);
  setField(form, 'destination', trip.destination);
  setField(form, 'startDate', trip.startDate);
  setField(form, 'endDate', trip.endDate);
  for (const control of ['tripCategoryId', 'routeId']) {
    const select = form.querySelector<HTMLSelectElement>(`[formControlName="${control}"]`)!;
    select.selectedIndex = 1;
    select.dispatchEvent(new Event('change'));
  }
}

function submit(form: HTMLFormElement) {
  form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
}

function setField(form: HTMLFormElement, control: string, value: string) {
  const field = form.querySelector<HTMLInputElement>(`[formControlName="${control}"]`)!;
  field.value = value;
  field.dispatchEvent(new Event('input'));
}

function accessToken(...permissions: string[]): string {
  const claims = btoa(JSON.stringify({ permissions })).replace(/=+$/, '');
  return `header.${claims}.signature`;
}
