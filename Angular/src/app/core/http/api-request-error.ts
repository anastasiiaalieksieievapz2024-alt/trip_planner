import { HttpErrorResponse } from '@angular/common/http';

export type ApiRequestErrorKind = 'network' | 'unauthorized' | 'forbidden' | 'not-found' | 'failed';

const kindsByStatus: Readonly<Partial<Record<number, ApiRequestErrorKind>>> = {
  0: 'network',
  401: 'unauthorized',
  403: 'forbidden',
  404: 'not-found',
};

export class ApiRequestError extends Error {
  readonly kind: ApiRequestErrorKind;

  constructor(readonly response: HttpErrorResponse) {
    super(response.message, { cause: response });
    this.name = 'ApiRequestError';
    this.kind = kindsByStatus[response.status] ?? 'failed';
  }
}
