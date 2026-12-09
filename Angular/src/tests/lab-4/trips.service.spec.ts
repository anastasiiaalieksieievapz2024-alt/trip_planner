import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom, of } from 'rxjs';
import { AuthSession } from '../../app/core/auth/auth-session';
import { TripDocument, TripsService } from '../../app/features/trips/trips';

describe('TripsService — HTTP-запити для документів', () => {
  const tripId = 12;
  const documentId = 7;
  const document: Omit<TripDocument, 'id'> = {
    name: 'Квиток',
    category: 'Транспорт',
    required: true,
    ready: false,
    expiresOn: null,
  };
  let trips: TripsService;
  let http: HttpTestingController;
  let token: string | null;

  beforeEach(() => {
    token = 'test-token';
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        // Тестовий HTTP-бекенд перехоплює запити, а тести задають відповіді API.
        provideHttpClientTesting(),
        { provide: AuthSession, useValue: { token: () => of(token) } },
      ],
    });
    trips = TestBed.inject(TripsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('створює документ через POST із токеном Bearer і повертає збережені дані', async () => {
    const saved = { ...document, id: documentId };
    // Підписка запускає HTTP-запит до того, як тест перевірить його через expectOne.
    const result = firstValueFrom(trips.saveDocument(tripId, document));

    const request = http.expectOne({ method: 'POST', url: '/api/trips/12/documents' });
    expect(request.request.headers.get('Authorization')).toBe('Bearer test-token');
    expect(request.request.body).toEqual(document);
    request.flush(saved);

    await expect(result).resolves.toEqual(saved);
  });

  it('оновлює документ через PUT за його ідентифікатором', async () => {
    const updated = { ...document, ready: true };
    const result = firstValueFrom(trips.saveDocument(tripId, updated, documentId));

    const request = http.expectOne({ method: 'PUT', url: '/api/trips/12/documents/7' });
    expect(request.request.body).toEqual(updated);
    request.flush({ ...updated, id: documentId });

    await expect(result).resolves.toEqual({ ...updated, id: documentId });
  });

  it('завантажує вкладення документа як Blob', async () => {
    const file = new Blob(['Ticket'], { type: 'text/plain' });
    const result = firstValueFrom(trips.file(tripId, 'documents', documentId));

    const request = http.expectOne({ method: 'GET', url: '/api/trips/12/documents/7/file' });
    expect(request.request.responseType).toBe('blob');
    request.flush(file);

    await expect(result).resolves.toBe(file);
  });

  it('отримує список документів вибраної подорожі', async () => {
    const documents = [{ ...document, id: documentId }, { ...document, id: 8, name: 'Паспорт' }];
    const result = firstValueFrom(trips.documents(tripId));

    http.expectOne({ method: 'GET', url: '/api/trips/12/documents' }).flush(documents);

    await expect(result).resolves.toEqual(documents);
  });

  it('завершує видалення документа після відповіді 204 без тіла', async () => {
    const result = firstValueFrom(trips.deleteDocument(tripId, documentId));

    const request = http.expectOne({ method: 'DELETE', url: '/api/trips/12/documents/7' });
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 204, statusText: 'No Content' });

    await expect(result).resolves.toBeNull();
  });

  it('блокує завантаження без токена до надсилання HTTP-запиту', async () => {
    token = null;
    const result = firstValueFrom(trips.file(tripId, 'documents', documentId));

    http.expectNone('/api/trips/12/documents/7/file');
    await expect(result).rejects.toMatchObject({
      kind: 'unauthorized',
      response: { status: 401 },
    });
  });
});
