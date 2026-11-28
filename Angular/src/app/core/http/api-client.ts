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
    return this.session.token().pipe(
      switchMap((token) =>
        token
          ? this.http.get<T>(path, { headers: { Authorization: `Bearer ${token}` } })
          : throwError(
              () => new ApiRequestError(new HttpErrorResponse({ status: 401, url: path })),
            ),
      ),
    );
  }
}
