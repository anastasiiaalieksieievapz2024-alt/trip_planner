import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { App } from './app';
import { appConfig } from './app.config';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: appConfig.providers,
    })
      .compileComponents();
  });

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
    ['/trips/12', 'Деталі поїздки', 'Поїздка № 12', '/trips/12/edit'],
    ['/trips/12/edit', 'Редагування поїздки', 'Поїздка № 12'],
    ['/trips/abc', 'Деталі поїздки', 'Некоректний ідентифікатор поїздки.'],
    ['/trips/0/edit', 'Редагування поїздки', 'Некоректний ідентифікатор поїздки.'],
  ])(
    'should render the correct page for %s',
    async (url: string, heading: string, description?: string, editLink?: string) => {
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
      if (editLink) {
        expect(main?.querySelector('a')?.getAttribute('href')).toBe(editLink);
      }
    },
  );
});
