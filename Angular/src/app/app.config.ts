import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideAuth0 } from '@auth0/auth0-angular';
import { routes } from './app.routes';
import { auth0Audience, auth0ClientId, auth0Configured, auth0Domain } from './core/auth/auth.config';
import { apiErrorInterceptor } from './core/http/api-error-interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding({ queryParams: false })),
    provideHttpClient(withInterceptors([apiErrorInterceptor])),
    ...(auth0Configured
      ? [
          provideAuth0({
            domain: auth0Domain,
            clientId: auth0ClientId,
            authorizationParams: {
              audience: auth0Audience,
              redirect_uri: window.location.origin,
            },
          }),
        ]
      : []),
  ],
};
