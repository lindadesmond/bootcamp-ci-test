import {
  HttpClient,
  HttpErrorResponse,
  HttpInterceptorFn,
  HttpResponse,
} from '@angular/common/http';
import { inject, Injectable, Injector, signal } from '@angular/core';
import { tap } from 'rxjs';
import { API_URL } from '../data/api-url';

const EVERY = 5_000;

// Is the API there? One answer for the whole portal: the banner at the top
// reads it. While it is not, we knock every five seconds; the banner goes
// away by itself.
@Injectable({ providedIn: 'root' })
export class Connection {
  private readonly injector = inject(Injector);
  private readonly url = inject(API_URL);
  private knocking: ReturnType<typeof setTimeout> | null = null;

  private readonly state = signal(false);
  readonly lost = this.state.asReadonly();

  // ANY answer, a 404 too, says: somebody is there
  heard(): void {
    this.state.set(false);
    if (this.knocking !== null) {
      clearTimeout(this.knocking);
      this.knocking = null;
    }
  }

  notHeard(): void {
    this.state.set(true);
    this.knocking ??= setTimeout(() => {
      this.knocking = null;
      // HttpClient needs the interceptor, which needs us: so ask for it
      // here, not in a field. The interceptor hears the answer for us.
      this.injector.get(HttpClient).get(`${this.url}/about`)
        .subscribe({ error: () => undefined });
    }, EVERY);
  }
}

export const connection: HttpInterceptorFn = (request, next) => {
  const state = inject(Connection);
  // Only OUR API: another address says nothing about it
  if (!request.url.startsWith(`${inject(API_URL)}/`)) {
    return next(request);
  }
  return next(request).pipe(
    tap({
      next: (event) => {
        if (event instanceof HttpResponse) {
          state.heard();
        }
      },
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse) {
          if (error.status === 0) {
            state.notHeard();
          } else {
            state.heard();
          }
        }
      },
    }),
  );
};
