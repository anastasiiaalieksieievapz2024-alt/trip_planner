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

  beforeAll(() => {
    // jsdom doesn't implement native modal dialogs.
    Object.defineProperties(HTMLDialogElement.prototype, {
      showModal: {
        configurable: true,
        value(this: HTMLDialogElement) {
          this.setAttribute('open', '');
          this.querySelector<HTMLElement>('[autofocus], form input')?.focus();
        },
      },
      close: {
        configurable: true,
        value(this: HTMLDialogElement) {
          this.removeAttribute('open');
        },
      },
    });
  });

  afterAll(() => {
    Reflect.deleteProperty(HTMLDialogElement.prototype, 'showModal');
    Reflect.deleteProperty(HTMLDialogElement.prototype, 'close');
  });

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
            user$: of(null),
            token: () => of(token),
          },
        },
      ],
    }).compileComponents();
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('opens the home page with two trip actions and left navigation', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    expect(router.url).toBe('/home');
    expect(page.querySelector('main h1')?.textContent).toBe('Головна');
    expect(
      Array.from(page.querySelectorAll('main a'), (link) => link.getAttribute('href')),
    ).toEqual(['/trips']);
    buttonByText(page, 'Створити подорож').click();
    fixture.detectChanges();
    expect(page.querySelector('dialog[open]')?.getAttribute('aria-label')).toBe('Нова поїздка');
    expect(router.url).toBe('/home');
    const http = TestBed.inject(HttpTestingController);
    (await vi.waitFor(() => http.expectOne('/api/trips/categories'))).flush([category]);
    (await vi.waitFor(() => http.expectOne('/api/routes'))).flush([]);
    page.querySelector('dialog')?.dispatchEvent(new Event('cancel', { cancelable: true }));
    fixture.detectChanges();
    expect(page.querySelector('dialog')).toBeNull();
    http.expectNone({ method: 'POST', url: '/api/trips' });
    expect(page.querySelector('aside nav')?.textContent).toContain('Маршрути');
    expect(page.querySelector('.topbar')).toBeTruthy();
  });

  it('shows only sign-in and its signature when a guest opens the root URL', async () => {
    token = null;
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/');
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    expect(router.url).toBe('/sign-in?returnTo=%2Fhome');
    expect(page.querySelector('main h1')?.textContent).toBe('Вхід до Trip Planner');
    expect(page.querySelector('footer')?.textContent?.trim()).toBe('Trip Planner');
    expect(page.querySelector('aside, header, nav, .menu-button')).toBeNull();
  });

  it('opens the trips page and loads its next page', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    await router.navigateByUrl('/trips');
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const request = await vi.waitFor(() => http.expectOne('/api/trips?page=1'));
    request.flush({ items: [trip], totalCount: 11, totalPages: 2 });
    await fixture.whenStable();
    fixture.detectChanges();

    const compiled = fixture.nativeElement as HTMLElement;
    expect(router.url).toBe('/trips');
    expect(compiled.querySelector('main h1')?.textContent).toBe('Мої подорожі');
    expect(buttonByText(compiled, '＋ Створити поїздку')).toBeTruthy();
    expect(compiled.querySelector('app-trip-list li a')?.getAttribute('href')).toBe('/trips/12');
    expect(compiled.querySelector('app-trip-list li')?.textContent).toContain(trip.category);

    const nextPage = compiled.querySelector<HTMLButtonElement>(
      'app-trip-list nav button:last-child',
    );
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
    expect(list.querySelector('[role="status"]')?.textContent).toContain(
      'Поїздок на цій сторінці немає.',
    );
    expect(list.querySelector('[role="alert"]')).toBeNull();

    const form = list.querySelector<HTMLFormElement>('form[role="search"]')!;
    const input = form.querySelector<HTMLInputElement>('input')!;
    input.value = 'Львів';
    input.dispatchEvent(new Event('input'));
    submit(form);
    fixture.detectChanges();
    const search = await vi.waitFor(() =>
      http.expectOne((request) => request.url.startsWith('/api/trips?page=1&search=')),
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
        return url.pathname === '/api/trips' && url.searchParams.get('search') === destination;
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
      expect(main?.querySelector('h1, dialog h2')?.textContent).toBe(heading);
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
    expect(main?.querySelector('.trip-hero h1')?.textContent).toBe(trip.tripName);
    expect(main?.textContent).toContain('Подорож до Львова');
    expect(main?.textContent).toContain('28.11.2026 – 30.11.2026');
    expect(main?.textContent).toContain(trip.category);
    expect(buttonByText(page, 'Редагувати поїздку')).toBeTruthy();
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

  it('edits a trip in a dialog over the list and refreshes the list after saving', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    const http = TestBed.inject(HttpTestingController);
    await router.navigateByUrl('/trips');
    (await vi.waitFor(() => http.expectOne('/api/trips?page=1')))
      .flush({ items: [trip], totalCount: 1, totalPages: 1 });
    await fixture.whenStable();
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    buttonByText(page, 'Редагувати').click();
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne('/api/trips/12'))).flush(trip);
    (await vi.waitFor(() => http.expectOne('/api/trips/categories'))).flush([category]);
    await fixture.whenStable();
    fixture.detectChanges();

    const form = page.querySelector<HTMLFormElement>('dialog[open] form')!;
    const updated = { ...trip, tripName: 'Оновлена поїздка зі списку' };
    setField(form, 'tripName', updated.tripName);
    submit(form);
    (await vi.waitFor(() => http.expectOne({ method: 'PUT', url: '/api/trips/12' }))).flush(updated);
    (await vi.waitFor(() => http.expectOne('/api/trips?page=1')))
      .flush({ items: [updated], totalCount: 1, totalPages: 1 });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(router.url).toBe('/trips');
    expect(page.querySelector('dialog')).toBeNull();
    expect(page.textContent).toContain(updated.tripName);
  });

  it('loads every itinerary page when the map is opened and keeps stops without coordinates', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    const navigation = TestBed.inject(Router).navigateByUrl('/trips/12');
    (await vi.waitFor(() => http.expectOne('/api/trips/12'))).flush(trip);
    await navigation;
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    const toggle = page.querySelector<HTMLButtonElement>('#trip-tab-itinerary')!;
    const overview = page.querySelector<HTMLButtonElement>('#trip-tab-overview')!;
    const endpoint = '/api/trips/12/itinerary';
    http.expectNone((request) => request.url.startsWith(endpoint));
    overview.focus();
    overview.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true, cancelable: true }));
    fixture.detectChanges();
    expect(document.activeElement).toBe(toggle);
    expect(overview.getAttribute('aria-selected')).toBe('true');
    expect(toggle.tabIndex).toBe(0);
    http.expectNone((request) => request.url.startsWith(endpoint));
    toggle.click();
    fixture.detectChanges();

    const item = {
      type: 'Активність',
      startDateTime: '2026-11-30T10:00:00',
      endDateTime: '2026-11-30T11:00:00',
      address: null,
      latitude: null,
      longitude: null,
    };
    const first = await vi.waitFor(() =>
      http.expectOne(`${endpoint}?page=1&pageSize=100&sortBy=startDateTime`),
    );
    first.flush({ page: 1, totalPages: 2, items: [{ ...item, itemId: 1, title: 'Музей' }] });
    const second = await vi.waitFor(() =>
      http.expectOne(`${endpoint}?page=2&pageSize=100&sortBy=startDateTime`),
    );
    second.flush({ page: 2, totalPages: 2, items: [{ ...item, itemId: 2, title: 'Готель' }] });
    await fixture.whenStable();
    fixture.detectChanges();

    const route = page.querySelector('#trip-itinerary-panel')!;
    expect(toggle.getAttribute('aria-selected')).toBe('true');
    expect(page.querySelector('[role="tabpanel"]')?.getAttribute('aria-labelledby')).toBe(toggle.id);
    expect(Array.from(route.querySelectorAll('li strong'), (stop) => stop.textContent)).toEqual([
      'Музей',
      'Готель',
    ]);
    expect(route.textContent).toContain('Координати відсутні');
    expect(route.querySelector('app-trip-map')).toBeNull();
  });

  it('shows trip members and adds a participant by email', async () => {
    const { fixture, page, http } = await openTripDetails();
    const owner = { userId: 5, fullName: 'Власник', email: 'owner@example.test', role: 'Owner' };
    const member = {
      userId: 9,
      fullName: 'Новий учасник',
      email: 'member@example.test',
      role: 'Participant',
    };
    buttonByText(page, 'Учасники').click();
    fixture.detectChanges();
    const url = '/api/trips/12/members?page=1&pageSize=100';
    (await vi.waitFor(() => http.expectOne(url))).flush({ items: [owner], page: 1, totalPages: 1 });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(page.querySelector('app-members-panel')?.textContent).toContain(owner.email);

    expect(page.querySelector('app-members-panel form')).toBeNull();
    buttonByText(page, 'Додати учасника').click();
    fixture.detectChanges();
    const form = page.querySelector<HTMLFormElement>('app-members-panel dialog[open] form')!;
    const field = form.querySelector<HTMLInputElement>('input')!;
    field.value = member.email;
    field.dispatchEvent(new Event('input'));
    submit(form);
    const add = await vi.waitFor(() =>
      http.expectOne({ method: 'POST', url: '/api/trips/12/members' }),
    );
    expect(add.request.body).toEqual({ email: member.email, role: 'Participant' });
    add.flush(member);
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne(url))).flush({
      items: [owner, member],
      page: 1,
      totalPages: 1,
    });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(page.querySelector('app-members-panel')?.textContent).toContain(member.fullName);
  });

  it('loads trip comments and posts through the trip comments endpoint', async () => {
    token = accessToken('read:trips', 'read:comments', 'create:comments');
    const { fixture, page, http } = await openTripDetails();
    buttonByText(page, 'Коментарі').click();
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne('/api/test/protected'))).flush({ plannerUserId: 5 });
    const url = '/api/trips/12/comments';
    (await vi.waitFor(() => http.expectOne(url))).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(page.querySelector('app-comments-panel')?.textContent).toContain(
      'Коментарів поки немає.',
    );

    expect(page.querySelector('app-comments-panel form')).toBeNull();
    buttonByText(page, 'Додати коментар').click();
    fixture.detectChanges();
    const form = page.querySelector<HTMLFormElement>('app-comments-panel dialog[open] form')!;
    const textarea = form.querySelector('textarea')!;
    textarea.value = 'Зустріч біля вокзалу';
    textarea.dispatchEvent(new Event('input'));
    submit(form);
    const request = await vi.waitFor(() => http.expectOne({ method: 'POST', url }));
    expect(request.request.body).toEqual({ content: textarea.value });
    const comment = {
      commentId: 'trip-1',
      userId: 5,
      author: 'Власник',
      content: textarea.value,
      createdAt: '2026-11-30T09:00:00Z',
    };
    request.flush(comment);
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne(url))).flush([comment]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(page.querySelector('app-comments-panel')?.textContent).toContain(comment.content);
  });

  it('uses the route sharing endpoint and displays a client link', async () => {
    token = accessToken('read:routes', 'share:routes');
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    await TestBed.inject(Router).navigateByUrl('/routes/7');
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne('/api/routes/7'))).flush({
      routeId: 7,
      ownerId: 5,
      name: 'Маршрут Львовом',
      description: null,
      isShared: true,
      tripId: null,
      points: [],
    });
    (await vi.waitFor(() => http.expectOne('/api/test/protected'))).flush({ plannerUserId: 5 });
    await fixture.whenStable();
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    buttonByText(page, 'Поширити маршрут').click();
    const share = await vi.waitFor(() =>
      http.expectOne({ method: 'POST', url: '/api/routes/7/share' }),
    );
    expect(share.request.body).toEqual({});
    share.flush({ routeId: 7, isShared: true, url: '/api/routes/7' });
    fixture.detectChanges();
    expect(page.querySelector<HTMLInputElement>('main input[type="url"]')?.value).toMatch(
      /\/routes\/7$/,
    );
  });

  it('opens a private editable template when copying another owner’s route', async () => {
    token = accessToken('read:routes', 'read:itinerary', 'create:routes');
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const router = TestBed.inject(Router);
    const http = TestBed.inject(HttpTestingController);
    const shared = {
      routeId: 7, ownerId: 2, tripId: null, name: 'Львів пішки',
      description: null, isShared: true, points: [],
    };
    await router.navigateByUrl('/routes/7');
    (await vi.waitFor(() => http.expectOne('/api/routes/7'))).flush(shared);
    (await vi.waitFor(() => http.expectOne('/api/test/protected'))).flush({ plannerUserId: 5 });
    await fixture.whenStable();
    fixture.detectChanges();

    const page = fixture.nativeElement as HTMLElement;
    buttonByText(page, 'Редагувати у своїй копії').click();
    fixture.detectChanges();
    http.expectNone({ method: 'POST', url: '/api/routes/7/copy' });
    buttonByText(page.querySelector('dialog[open]') as HTMLElement, 'Створити копію').click();
    const copy = { ...shared, routeId: 9, ownerId: 5, isShared: false };
    (await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/routes/7/copy' }))).flush(copy);
    (await vi.waitFor(() => http.expectOne('/api/routes/9'))).flush(copy);
    (await vi.waitFor(() => http.expectOne('/api/test/protected'))).flush({ plannerUserId: 5 });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(router.url).toBe('/routes/9');
    expect(page.textContent).toContain('Створено твій приватний шаблон');
    expect(buttonByText(page, 'Додати точку')).toBeTruthy();
  });

  it('creates a trip from the form with the selected category and route template', async () => {
    const { fixture, http, router, page, form } = await openCreateForm();
    expect(page.querySelector('dialog[open] h2')?.textContent).toBe('Нова поїздка');
    expect(form.ownerDocument.activeElement).toBe(
      form.querySelector('[formControlName="tripName"]'),
    );
    expect(form.textContent).toContain('Шаблон подорожі');
    expect(form.textContent).not.toContain('Копія маршруту');
    fillCreateForm(form);
    submit(form);

    const create = await vi.waitFor(() => http.expectOne({ method: 'POST', url: '/api/trips' }));
    fixture.detectChanges();
    expect(form.getAttribute('aria-busy')).toBe('true');
    expect(page.querySelector('main [role="status"]')?.textContent).toContain('Збереження поїздки');
    expect(create.request.body).toMatchObject({
      tripCategoryId: 1,
      routeId: 4,
      tripName: trip.tripName,
    });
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
    expect(form.querySelector('#trip-category-error')?.textContent).toContain(
      'Виберіть категорію.',
    );
    expect(form.querySelector('[formControlName="routeId"]')?.textContent).toContain('Порожній маршрут');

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
    expect(request.request.body).toMatchObject({
      startDate: trip.startDate,
      endDate: trip.endDate,
    });
    request.flush('Route points must fit within the trip dates.', {
      status: 400,
      statusText: 'Bad Request',
    });
    fixture.detectChanges();

    expect(
      page.querySelector('[aria-labelledby="server-validation-heading"]')?.textContent,
    ).toContain('Route points must fit within the trip dates.');
    expect(router.url).toBe('/trips/new');
    expect(form.querySelector<HTMLInputElement>('[formControlName="tripName"]')?.value).toBe(
      trip.tripName,
    );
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
    expect(page.querySelector('dialog[open] h2')?.textContent).toBe('Редагування поїздки');
    expect(form.querySelector<HTMLInputElement>('[formControlName="tripName"]')?.value).toBe(
      trip.tripName,
    );
    setField(form, 'tripName', 'Оновлена поїздка');
    form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));

    const update = await vi.waitFor(() => http.expectOne({ method: 'PUT', url: '/api/trips/12' }));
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
    buttonByText(page, 'Видалити поїздку').click();
    fixture.detectChanges();
    http.expectNone({ method: 'DELETE', url: '/api/trips/12' });
    let dialog = page.querySelector<HTMLDialogElement>('dialog[open]')!;
    buttonByText(dialog, 'Скасувати').click();
    fixture.detectChanges();
    expect(page.querySelector('dialog')).toBeNull();
    http.expectNone({ method: 'DELETE', url: '/api/trips/12' });

    buttonByText(page, 'Видалити поїздку').click();
    fixture.detectChanges();
    dialog = page.querySelector<HTMLDialogElement>('dialog[open]')!;
    buttonByText(dialog, 'Підтвердити видалення').click();
    const deletion = await vi.waitFor(() =>
      http.expectOne({ method: 'DELETE', url: '/api/trips/12' }),
    );
    fixture.detectChanges();
    dialog.dispatchEvent(new Event('cancel', { cancelable: true }));
    fixture.detectChanges();
    expect(dialog.open).toBe(true);
    deletion.flush(null, { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect(dialog.querySelector('[role="alert"]')).toBeTruthy();
    buttonByText(dialog, 'Підтвердити видалення').click();
    (await vi.waitFor(() => http.expectOne({ method: 'DELETE', url: '/api/trips/12' })))
      .flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(page.querySelector('dialog')).toBeNull();
    expect(page.textContent).toContain('Поїздку видалено.');
  });
});

async function openTripDetails() {
  const fixture = TestBed.createComponent(App);
  fixture.detectChanges();
  const http = TestBed.inject(HttpTestingController);
  const navigation = TestBed.inject(Router).navigateByUrl('/trips/12');
  (await vi.waitFor(() => http.expectOne('/api/trips/12'))).flush(trip);
  await navigation;
  fixture.detectChanges();
  const page = fixture.nativeElement as HTMLElement;
  return { fixture, page, http };
}

function buttonByText(root: HTMLElement, label: string) {
  const button = Array.from(root.querySelectorAll('button')).find(
    (element) => element.textContent?.trim() === label,
  );
  if (!button) throw new Error(`Button not found: ${label}`);
  return button;
}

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
