import {
  HttpClient,
  HttpErrorResponse,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { ErrorHandler } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { App } from '../app';
import { appConfig } from '../app.config';
import { Session } from '../auth/session';
import { API_URL } from '../data/api-url';
import { ProblemMessage } from '../shared/problem-message';
import { Connection, connection } from './connection';
import { PATIENCE, retryReads } from './retry-reads';

const GONE = { status: 0, statusText: '' };
const STARTING = { status: 503, statusText: 'Service Unavailable' };

function setUp(...interceptors: Parameters<typeof withInterceptors>[0]) {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(withInterceptors(interceptors)),
      provideHttpClientTesting(),
    ],
  });
  return {
    http: TestBed.inject(HttpClient),
    api: TestBed.inject(HttpTestingController),
  };
}

// Our clock: vi.advanceTimersByTime(500) is half a second in no time
beforeEach(() => vi.useFakeTimers());
afterEach(() => vi.useRealTimers());

describe('retryReads', () => {
  it('asks again when the network blinks, and the page never knows', () => {
    const { http, api } = setUp(retryReads);
    let answer: unknown = 'nothing yet';
    http.get('/api/runs').subscribe((runs) => (answer = runs));
    api.expectOne('/api/runs').error(new ProgressEvent('error'), GONE);
    api.expectNone('/api/runs'); // not at once: first a pause
    vi.advanceTimersByTime(500);
    api.expectOne('/api/runs').flush(null, STARTING);
    vi.advanceTimersByTime(1500);
    api.expectOne('/api/runs').flush(['March']);
    expect(answer).toEqual(['March']);
  });

  it('gives up after three tries', () => {
    const { http, api } = setUp(retryReads);
    let status = -1;
    http.get('/api/runs').subscribe({
      error: (e: HttpErrorResponse) => (status = e.status),
    });
    for (const pause of [500, 1500, 60_000]) {
      api.expectOne('/api/runs').flush(null, STARTING);
      vi.advanceTimersByTime(pause);
    }
    api.expectNone('/api/runs');
    expect(status).toBe(503);
  });

  it('does not ask again after a real answer, even a "no"', () => {
    const { http, api } = setUp(retryReads);
    for (const status of [400, 401, 403, 404, 409, 500]) {
      let seen = 0;
      http.get('/api/x').subscribe({
        error: (e: HttpErrorResponse) => (seen = e.status),
      });
      api.expectOne('/api/x').flush(null, { status, statusText: 'No' });
      vi.advanceTimersByTime(60_000);
      api.expectNone('/api/x');
      expect(seen).toBe(status);
    }
  });

  it('NEVER sends a change twice', () => {
    const { http, api } = setUp(retryReads);
    let failed = false;
    http.post('/api/runs', {}).subscribe({ error: () => (failed = true) });
    api.expectOne('/api/runs').error(new ProgressEvent('error'), GONE);
    vi.advanceTimersByTime(60_000);
    api.expectNone('/api/runs');
    expect(failed).toBe(true);
  });

  it('does not wait for ever for a read', () => {
    const { http } = setUp(retryReads);
    let name = '';
    http.get('/api/runs').subscribe({ error: (e: Error) => (name = e.name) });
    vi.advanceTimersByTime(PATIENCE);
    expect(name).toBe('TimeoutError');
  });
});

describe('Connection', () => {
  it('is lost without an answer, and back with any answer', () => {
    const { http, api } = setUp(connection);
    const lost = TestBed.inject(Connection).lost;
    http.get('/api/runs').subscribe({ error: () => undefined });
    api.expectOne('/api/runs').error(new ProgressEvent('error'), GONE);
    expect(lost()).toBe(true);
    http.get('/api/x').subscribe({ error: () => undefined });
    api.expectOne('/api/x').flush(null, { status: 404, statusText: 'No' });
    expect(lost()).toBe(false);
  });

  it('knocks every five seconds until somebody answers', () => {
    const { http, api } = setUp(connection);
    const lost = TestBed.inject(Connection).lost;
    http.get('/api/runs').subscribe({ error: () => undefined });
    api.expectOne('/api/runs').error(new ProgressEvent('error'), GONE);
    vi.advanceTimersByTime(5_000);
    api.expectOne('/api/about').error(new ProgressEvent('error'), GONE);
    vi.advanceTimersByTime(5_000);
    api.expectOne('/api/about').flush({});
    expect(lost()).toBe(false);
    vi.advanceTimersByTime(60_000);
    api.expectNone('/api/about');
  });

  it('listens to our API only', () => {
    const { http, api } = setUp(connection);
    http.get('https://rates.example.com/usd')
      .subscribe({ error: () => undefined });
    api.expectOne('https://rates.example.com/usd')
      .error(new ProgressEvent('error'), GONE);
    expect(TestBed.inject(Connection).lost()).toBe(false);
  });
});

describe('PortalErrorHandler', () => {
  function portal(signedIn = true) {
    vi.useRealTimers();
    TestBed.configureTestingModule({
      providers: [...appConfig.providers, ...provideFakeApi()],
    });
    const api = TestBed.inject(FakeApi);
    if (signedIn) {
      const person = FakeApi.people['tunde.pay'];
      TestBed.inject(Session).start(person, api.issue(person));
    }
    const inConsole = vi.spyOn(console, 'error').mockReturnValue(undefined);
    const fixture = TestBed.createComponent(App);
    const errors = TestBed.inject(ErrorHandler);
    const page = fixture.nativeElement as HTMLElement;
    const wait = async () => {
      await new Promise((done) => setTimeout(done, 100));
      await fixture.whenStable();
    };
    const reports = () => api.asked.filter((a) => a.includes('client-errors'));
    return { api, errors, page, wait, reports, inConsole };
  }
  afterEach(() => vi.restoreAllMocks());

  it('says it in the page, and in the console', async () => {
    const { errors, page, wait, inConsole } = portal();
    errors.handleError(new TypeError('x is undefined'));
    await wait();
    expect(page.querySelector('#our-mistake code')?.textContent)
      .toMatch(/^[0-9a-f]{8}$/);
    expect(inConsole).toHaveBeenCalled();
    page.querySelector<HTMLElement>('#our-mistake > button')?.click();
    await wait();
    expect(page.querySelector('#our-mistake')).toBeNull();
  });

  it('tells the API: what, where, and the same reference', async () => {
    const { api, errors, page, wait, reports } = portal();
    errors.handleError(new TypeError('x is undefined'));
    await wait();
    expect(reports()).toEqual(['POST /api/client-errors']);
    expect(api.lastReport?.body)
      .toEqual({ message: 'TypeError: x is undefined', page: '/' });
    expect(api.lastReport?.headers.get('X-Correlation-Id')?.slice(0, 8))
      .toBe(page.querySelector('#our-mistake code')?.textContent);
  });

  it('tells it once, however often it happens', async () => {
    const { errors, wait, reports } = portal();
    for (let i = 0; i < 60; i++) {
      errors.handleError(new TypeError('x is undefined'));
    }
    await wait();
    expect(reports().length).toBe(1);
    for (let i = 0; i < 60; i++) {
      errors.handleError(new Error(`another one, ${i}`));
    }
    await wait();
    expect(reports().length).toBe(5);
  });

  it('never reports that a report failed', async () => {
    const { api, errors, wait, inConsole } = portal();
    api.offline = true;
    errors.handleError(new TypeError('x is undefined'));
    await wait();
    expect(inConsole).toHaveBeenCalledTimes(1);
  });

  it('sends nothing for a stranger', async () => {
    const { errors, wait, reports } = portal(false);
    errors.handleError(new TypeError('x is undefined'));
    await wait();
    expect(reports()).toEqual([]);
  });
});

describe('ProblemMessage', () => {
  it('shows the reference of a failure of ours, and only then', async () => {
    vi.useRealTimers();
    const fixture = TestBed.createComponent(ProblemMessage);
    const page = fixture.nativeElement as HTMLElement;
    const show = async (status: number) => {
      fixture.componentRef.setInput('error', new HttpErrorResponse({
        status, error: { correlationId: '5f3c2a10d4e84c7b9a7e1f6b2c3d4e5f' },
      }));
      await fixture.whenStable();
      return page.querySelector('code')?.textContent;
    };
    expect([await show(500), await show(404)])
      .toEqual(['5f3c2a10', undefined]);
  });
});

describe('an API on another address', () => {
  it('gets the token, and tells us when it is not there', () => {
    vi.useRealTimers();
    const url = 'https://api.example.com/api';
    TestBed.configureTestingModule({
      providers: [
        ...appConfig.providers,
        provideHttpClientTesting(),
        { provide: API_URL, useValue: url },
      ],
    });
    TestBed.inject(Session).start(FakeApi.people['tunde.pay'], {
      accessToken: 'access-1', tokenType: 'Bearer', expiresIn: 900,
      refreshToken: 'refresh-1', refreshExpires: '2027-04-19T09:00:00+01:00',
    });
    const fixture = TestBed.createComponent(App);
    const page = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpClient);
    const api = TestBed.inject(HttpTestingController);
    http.post(`${url}/runs`, {}).subscribe({ error: () => undefined });
    http.get('https://api.example.com.bad.example/api/runs').subscribe();
    const ours = api.expectOne(`${url}/runs`);
    const other = api.expectOne((r) => r.url.includes('bad.example'));
    expect([ours, other].map((r) => r.request.headers.get('Authorization')))
      .toEqual(['Bearer access-1', null]);
    ours.error(new ProgressEvent('error'), GONE);
    fixture.detectChanges(); // not whenStable: a page may still be asking
    expect(page.querySelector('#no-connection')?.textContent)
      .toContain('No connection');
    TestBed.inject(Connection).heard();
  });
});
