import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { switchMap, throwError } from 'rxjs';
import { AuthSession } from '../auth/auth-session';
import { ApiRequestError } from './api-request-error';

@Service()
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly session = inject(AuthSession);

  get<T>(path: `/api/${string}`) {
    return this.request<T>('GET', path);
  }

  post<T>(path: `/api/${string}`, body: object) {
    return this.request<T>('POST', path, body);
  }

  put<T>(path: `/api/${string}`, body: object) {
    return this.request<T>('PUT', path, body);
  }

  delete(path: `/api/${string}`) {
    return this.request<void>('DELETE', path);
  }

  private request<T>(
    method: 'GET' | 'POST' | 'PUT' | 'DELETE',
    path: `/api/${string}`,
    body?: object,
  ) {
    return this.session.token().pipe(
      switchMap((token) =>
        token
          ? this.http.request<T>(method, path, {
              body,
              headers: { Authorization: `Bearer ${token}` },
            })
          : throwError(
              () => new ApiRequestError(new HttpErrorResponse({ status: 401, url: path })),
            ),
      ),
    );
  }
}
