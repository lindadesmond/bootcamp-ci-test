import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import {
  catchError,
  finalize,
  map,
  Observable,
  shareReplay,
  switchMap,
  tap,
  throwError,
} from 'rxjs';
import { API_URL } from '../data/api-url';
import { TokenResponse, User } from '../data/models';

// Who is signed in: ONE object for the whole portal (providedIn: 'root').
// The header, the guards, the pages and the interceptor all ask this one.
//
// The tokens live in this object's memory and nowhere else. Loading the page
// again forgets them: you sign in again. localStorage would remember them,
// and give them to any script that ever gets into the page.
@Injectable({ providedIn: 'root' })
export class Session {
  private readonly http = inject(HttpClient);
  private readonly url = inject(API_URL);
  private readonly router = inject(Router);

  private tokens: TokenResponse | null = null;
  private refreshing: Observable<string> | null = null;

  private readonly current = signal<User | null>(null);
  readonly user = this.current.asReadonly(); // read it, never set it

  // What this person may open: the same rules as the API's policies. It
  // decides what we SHOW. The API decides what they GET.
  readonly can = computed(() => {
    const roles = this.current()?.roles ?? [];
    return {
      readStaff: roles.includes('HR') || roles.includes('Payroll'),
      readPay: roles.includes('Payroll'),
      ownPay: roles.includes('Employee'),
      changeStaff: roles.includes('HR'), // Week 13
      changePay: roles.includes('Payroll'),
    };
  });

  get accessToken(): string | null {
    return this.tokens?.accessToken ?? null;
  }

  signIn(userName: string, password: string): Observable<User> {
    return this.http
      .post<TokenResponse>(`${this.url}/auth/sign-in`, { userName, password })
      .pipe(
        // Two questions, one after the other: the token, then "who am I?"
        switchMap((tokens) =>
          this.http
            .get<User>(`${this.url}/auth/me`, {
              headers: { Authorization: `Bearer ${tokens.accessToken}` },
            })
            .pipe(tap((user) => this.start(user, tokens))),
        ),
      );
  }

  start(user: User, tokens: TokenResponse): void {
    this.tokens = tokens;
    this.current.set(user);
  }

  // Cancels the refresh token at the API, and forgets everything here. Also
  // when the API does not answer: nobody should be stuck signed in.
  signOut(): void {
    const refreshToken = this.tokens?.refreshToken;
    if (refreshToken) {
      this.http
        .post(`${this.url}/auth/sign-out`, { refreshToken })
        .subscribe({ error: () => undefined });
    }
    this.end();
    void this.router.navigateByUrl('/sign-in');
  }

  private end(): void {
    this.tokens = null;
    this.current.set(null);
  }

  // A new access token for the refresh token. A refresh token works ONCE,
  // and using it twice signs the account out everywhere (Week 10). So when
  // three questions get 401 together, they must share ONE refresh.
  refresh(): Observable<string> {
    if (this.refreshing) {
      return this.refreshing;
    }
    const refreshToken = this.tokens?.refreshToken ?? '';
    this.refreshing = this.http
      .post<TokenResponse>(`${this.url}/auth/refresh`, { refreshToken })
      .pipe(
        tap((tokens) => (this.tokens = tokens)),
        map((tokens) => tokens.accessToken),
        catchError((error: unknown) => {
          // 401: the session is over. No answer: it may not be.
          if (error instanceof HttpErrorResponse && error.status === 401) {
            this.end();
            void this.router.navigate(['/sign-in'], {
              queryParams: { returnUrl: this.router.url },
            });
          }
          return throwError(() => error);
        }),
        finalize(() => (this.refreshing = null)),
        shareReplay(1),
      );
    return this.refreshing;
  }
}
