import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { appConfig } from '../../app.config';
import { ApiRequestError } from './api-request-error';

describe('apiErrorInterceptor', () => {
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [...appConfig.providers, provideHttpClientTesting()],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('passes successful API responses through', async () => {
    const result = firstValueFrom(client.get('/api/trips/12'));
    http.expectOne('/api/trips/12').flush({ tripId: 12 });
    await expect(result).resolves.toEqual({ tripId: 12 });
  });

  it.each([
    [401, 'unauthorized'],
    [403, 'forbidden'],
    [404, 'not-found'],
    [500, 'failed'],
  ])('classifies API status %i as %s', async (status, kind) => {
    const result = firstValueFrom(client.get('/api/trips/12'));
    http.expectOne('/api/trips/12').flush(null, { status, statusText: 'Test error' });
    await expect(result).rejects.toMatchObject({ name: 'ApiRequestError', kind });
  });

  it('preserves response details needed by the form', async () => {
    const body = { errors: { TripName: ['Required'] } };
    const result = firstValueFrom(client.post('/api/trips', {}));
    http.expectOne('/api/trips').flush(body, { status: 400, statusText: 'Bad Request' });
    await expect(result).rejects.toMatchObject({
      response: { status: 400, error: body },
    });
  });

  it('classifies an API network failure', async () => {
    const result = firstValueFrom(client.get('/api/trips/12'));
    http.expectOne('/api/trips/12').error(new ProgressEvent('error'));
    await expect(result).rejects.toMatchObject({ name: 'ApiRequestError', kind: 'network' });
  });

  it('preserves Angular HTTP errors outside the API', async () => {
    const result = firstValueFrom(client.get('/assets/config.json'));
    http.expectOne('/assets/config.json').flush(null, { status: 404, statusText: 'Not Found' });
    await expect(result).rejects.toBeInstanceOf(HttpErrorResponse);
    await expect(result).rejects.not.toBeInstanceOf(ApiRequestError);
  });
});
