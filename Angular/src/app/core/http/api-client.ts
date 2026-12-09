import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { switchMap, throwError } from 'rxjs';
import { AuthSession } from '../auth/auth-session';
import { ApiRequestError } from './api-request-error';
import { apiUrl } from './api-url';

@Service()
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly session = inject(AuthSession);

  get<T>(path: `/${string}`) {
    return this.request<T>('GET', path);
  }

  file(path: `/${string}`) {
    const url = apiUrl(path);
    return this.session.token().pipe(switchMap((token) => token
      ? this.http.get(url, { responseType: 'blob', headers: { Authorization: `Bearer ${token}` } })
      : throwError(() => new ApiRequestError(new HttpErrorResponse({ status: 401, url }))),
    ));
  }

  post<T>(path: `/${string}`, body: object) {
    return this.request<T>('POST', path, body);
  }

  put<T>(path: `/${string}`, body: object) {
    return this.request<T>('PUT', path, body);
  }

  delete(path: `/${string}`) {
    return this.request<void>('DELETE', path);
  }

  private request<T>(
    method: 'GET' | 'POST' | 'PUT' | 'DELETE',
    path: `/${string}`,
    body?: object,
  ) {
    const url = apiUrl(path);
    return this.session.token().pipe(
      switchMap((token) =>
        token
          ? this.http.request<T>(method, url, {
              body,
              headers: { Authorization: `Bearer ${token}` },
            })
          : throwError(
              () => new ApiRequestError(new HttpErrorResponse({ status: 401, url })),
            ),
      ),
    );
  }
}
