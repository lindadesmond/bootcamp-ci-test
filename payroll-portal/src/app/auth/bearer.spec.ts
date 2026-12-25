import {
  HttpClient,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { bearer } from './bearer';
import { Session } from './session';

// Friday: every request passes the interceptor

const pair = (n: number) => ({
  accessToken: `access-${n}`,
  tokenType: 'Bearer',
  expiresIn: 900,
  refreshToken: `refresh-${n}`,
  refreshExpires: '2027-04-07T09:00:00+01:00',
});
const TOO_OLD = { status: 401, statusText: 'Unauthorized' };

function setUp(signedIn = true) {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(withInterceptors([bearer])),
      provideHttpClientTesting(),
      provideRouter([{ path: '**', children: [] }]),
    ],
  });
  if (signedIn) {
    TestBed.inject(Session).start(
      { userName: 'tunde.pay', roles: ['Payroll'], staffId: null }, pair(1));
  }
  const api = TestBed.inject(HttpTestingController);
  return {
    http: TestBed.inject(HttpClient),
    api,
    sent: (url: string) =>
      api.expectOne(url).request.headers.get('Authorization'),
  };
}

describe('bearer: the token goes with the request', () => {
  it('to our API', () => {
    const { http, sent } = setUp();
    http.get('/api/runs').subscribe();
    expect(sent('/api/runs')).toBe('Bearer access-1');
  });

  it('and to NOBODY else', () => {
    const { http, sent } = setUp();
    http.get('/api/runs').subscribe();
    expect(sent('/api/runs')).toBe('Bearer access-1');
    for (const other of ['https://rates.example.com/api/usd', '/apiary']) {
      http.get(other).subscribe();
      expect(sent(other)).toBeNull();
    }
  });

  it('not when nobody is signed in', () => {
    const { http, sent } = setUp(false);
    http.get('/api/runs').subscribe();
    expect(sent('/api/runs')).toBeNull();
  });
});

describe('bearer: an old token', () => {
  it('is refreshed, and the question asked again', () => {
    const { http, api } = setUp();
    let answer: unknown;
    http.get('/api/runs').subscribe((a) => (answer = a));
    api.expectOne('/api/runs').flush({}, TOO_OLD);
    api.expectOne('/api/auth/refresh').flush(pair(2));
    const again = api.expectOne('/api/runs');
    expect(again.request.headers.get('Authorization'))
      .toBe('Bearer access-2');
    again.flush(['2027-03']);
    expect(answer).toEqual(['2027-03']);
  });

  it('makes one refresh for three questions', () => {
    const { http, api } = setUp();
    const urls = ['/api/runs', '/api/departments', '/api/employees'];
    const answers: unknown[] = [];
    urls.forEach((u) => http.get(u).subscribe((a) => answers.push(a)));
    urls.forEach((u) => api.expectOne(u).flush({}, TOO_OLD));
    api.expectOne('/api/auth/refresh').flush(pair(2));
    urls.forEach((u) => api.expectOne(u).flush(u));
    expect(answers).toEqual(urls);
  });

  it('that arrives late uses the token that is already new', () => {
    const { http, api } = setUp();
    http.get('/api/runs').subscribe();
    http.get('/api/departments').subscribe();
    const slow = api.expectOne('/api/departments');
    api.expectOne('/api/runs').flush({}, TOO_OLD);
    api.expectOne('/api/auth/refresh').flush(pair(2));
    slow.flush({}, TOO_OLD);
    api.expectNone('/api/auth/refresh');
    expect(api.expectOne('/api/departments').request.headers
      .get('Authorization')).toBe('Bearer access-2');
  });

  it('asks again once, not for ever', () => {
    const { http, api } = setUp();
    let status = 0;
    http.get('/api/runs').subscribe({
      error: (e: { status: number }) => (status = e.status),
    });
    api.expectOne('/api/runs').flush({}, TOO_OLD);
    api.expectOne('/api/auth/refresh').flush(pair(2));
    api.expectOne('/api/runs').flush({}, TOO_OLD);
    api.verify(); // no third time
    expect(status).toBe(401);
  });

  it('is not the reason for a 403', () => {
    const { http, api } = setUp();
    let status = 0;
    http.get('/api/runs').subscribe({
      error: (e: { status: number }) => (status = e.status),
    });
    const request = api.expectOne('/api/runs');
    expect(request.request.headers.has('Authorization')).toBe(true);
    request.flush({}, { status: 403, statusText: 'Forbidden' });
    api.verify(); // no refresh
    expect(status).toBe(403);
  });
});
