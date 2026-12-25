import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  ErrorHandler,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import {
  provideRouter,
  TitleStrategy,
  withComponentInputBinding,
} from '@angular/router';
import { routes } from './app.routes';
import { bearer } from './auth/bearer';
import { connection } from './errors/connection';
import { PortalErrorHandler } from './errors/portal-error-handler';
import { retryReads } from './errors/retry-reads';
import { PortalTitle } from './routing/portal-title';

// The portal's Program.cs: what the whole app can ask for
export const appConfig: ApplicationConfig = {
  providers: [
    // Week 14: errors that nobody caught, also outside Angular
    provideBrowserGlobalErrorListeners(),
    { provide: ErrorHandler, useExisting: PortalErrorHandler },
    // :staffId in a path and ?returnUrl= fill the page's inputs
    provideRouter(routes, withComponentInputBinding()),
    // Every request of HttpClient passes through these, in this order; the
    // answer comes back the other way. So `connection` hears the end of the
    // story, and each new try of `retryReads` gets a token from `bearer`.
    provideHttpClient(withInterceptors([connection, retryReads, bearer])),
    { provide: TitleStrategy, useExisting: PortalTitle },
  ],
};
