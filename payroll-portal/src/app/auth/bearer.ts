import {
  HttpErrorResponse,
  HttpInterceptorFn,
  HttpRequest,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { API_URL } from '../data/api-url';
import { Session } from './session';

// These three do not need an access token, and a 401 from them is an answer
const OPEN = ['/auth/sign-in', '/auth/refresh', '/auth/sign-out'];

// Requests cannot be changed, only copied with a difference
function withToken<T>(request: HttpRequest<T>, token: string): HttpRequest<T> {
  return request.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
}

// Middleware for the browser: every request of HttpClient passes here on its
// way out, and its answer on the way back.
export const bearer: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  const url = inject(API_URL);

  // Only OUR API gets the token. Another address would get the key to
  // everything this person may see.
  const ours = request.url.startsWith(`${url}/`);
  const open = OPEN.some((path) => request.url === url + path);
  const token = session.accessToken;
  if (!ours || open || token === null) {
    return next(request);
  }

  return next(withToken(request, token)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401) {
        return throwError(() => error);
      }
      // Too old? Get a new one and ask ONCE more. (If another question has
      // refreshed in the meantime, its new token is here already.)
      const newest = session.accessToken;
      if (newest !== null && newest !== token) {
        return next(withToken(request, newest));
      }
      return session
        .refresh()
        .pipe(switchMap((fresh) => next(withToken(request, fresh))));
    }),
  );
};
