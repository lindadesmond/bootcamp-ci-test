import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { Role, TokenResponse, User } from '../data/models';
import { Session } from './session';

const user = (role: Role): User =>
  ({ userName: 'amina.hr', roles: [role], staffId: null });
const pair = (n: number): TokenResponse => ({
  accessToken: `access-${n}`,
  tokenType: 'Bearer',
  expiresIn: 900,
  refreshToken: `refresh-${n}`,
  refreshExpires: '2027-04-07T09:00:00+01:00',
});

function setUp() {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClientTesting(),
      provideRouter([{ path: '**', children: [] }]),
    ],
  });
  return {
    session: TestBed.inject(Session),
    api: TestBed.inject(HttpTestingController),
    router: TestBed.inject(Router),
  };
}

// Wednesday: a service that keeps something
describe('Session: who is signed in', () => {
  it('starts with nobody, who may do nothing', () => {
    const { session } = setUp();
    expect(session.user()).toBeNull();
    expect(Object.values(session.can())).toEqual(Array(5).fill(false));
  });

  it('knows what each role may open', () => {
    const { session } = setUp();
    const may = (role: Role) => {
      session.start(user(role), pair(1));
      const { readStaff, readPay, ownPay } = session.can();
      return [readStaff, readPay, ownPay];
    };
    expect(may('HR')).toEqual([true, false, false]);
    expect(may('Payroll')).toEqual([true, true, false]);
    expect(may('Employee')).toEqual([false, false, true]);
  });
});

// Thursday: the first questions to the API
describe('Session: signing in', () => {
  it('asks for a token, then who that is', () => {
    const { session, api } = setUp();
    let name = '';
    session.signIn('amina.hr', 'a-password').subscribe((u) => {
      name = u.userName;
    });
    const first = api.expectOne({ method: 'POST', url: '/api/auth/sign-in' });
    expect(first.request.body)
      .toEqual({ userName: 'amina.hr', password: 'a-password' });
    first.flush(pair(1));
    const second = api.expectOne('/api/auth/me');
    expect(second.request.headers.get('Authorization'))
      .toBe('Bearer access-1');
    second.flush(user('HR'));
    expect([name, session.user()?.userName, session.accessToken])
      .toEqual(['amina.hr', 'amina.hr', 'access-1']);
  });

  it('keeps nothing when the password is wrong', () => {
    const { session, api } = setUp();
    let status = 0;
    session.signIn('amina.hr', 'wrong').subscribe({
      error: (e: { status: number }) => (status = e.status),
    });
    api.expectOne('/api/auth/sign-in')
      .flush({}, { status: 401, statusText: 'Unauthorized' });
    expect([status, session.user(), session.accessToken])
      .toEqual([401, null, null]);
  });
});

// Friday: new tokens for old
describe('Session: refreshing and signing out', () => {
  it('swaps the refresh token for a new pair', () => {
    const { session, api } = setUp();
    session.start(user('HR'), pair(1));
    let token = '';
    session.refresh().subscribe((t) => (token = t));
    const request = api.expectOne('/api/auth/refresh');
    expect(request.request.body).toEqual({ refreshToken: 'refresh-1' });
    request.flush(pair(2));
    expect([token, session.accessToken]).toEqual(['access-2', 'access-2']);
  });

  it('shares one refresh between questions that fail together', () => {
    const { session, api } = setUp();
    session.start(user('HR'), pair(1));
    const got: string[] = [];
    session.refresh().subscribe((t) => got.push(t));
    session.refresh().subscribe((t) => got.push(t));
    session.refresh().subscribe((t) => got.push(t));
    api.expectOne('/api/auth/refresh').flush(pair(2)); // one, not three
    expect(got).toEqual(['access-2', 'access-2', 'access-2']);
  });

  it('refreshes again the next time', () => {
    const { session, api } = setUp();
    session.start(user('HR'), pair(1));
    session.refresh().subscribe();
    api.expectOne('/api/auth/refresh').flush(pair(2));
    session.refresh().subscribe();
    const next = api.expectOne('/api/auth/refresh');
    expect(next.request.body).toEqual({ refreshToken: 'refresh-2' });
  });

  it('ends the session when the refresh token is refused', async () => {
    const { session, api, router } = setUp();
    await router.navigateByUrl('/runs/2027-03');
    session.start(user('Payroll'), pair(1));
    session.refresh().subscribe({ error: () => undefined });
    api.expectOne('/api/auth/refresh')
      .flush({}, { status: 401, statusText: 'Unauthorized' });
    await vi.waitFor(() =>
      expect(router.url).toBe('/sign-in?returnUrl=%2Fruns%2F2027-03'));
    expect([session.user(), session.accessToken]).toEqual([null, null]);
  });

  it('does not end the session because the network is gone', () => {
    const { session, api } = setUp();
    session.start(user('HR'), pair(1));
    session.refresh().subscribe({ error: () => undefined });
    api.expectOne('/api/auth/refresh').error(new ProgressEvent('error'));
    expect(session.user()?.userName).toBe('amina.hr');
  });

  it('signs out here and at the API', async () => {
    const { session, api, router } = setUp();
    session.start(user('HR'), pair(1));
    session.signOut();
    expect(api.expectOne('/api/auth/sign-out').request.body)
      .toEqual({ refreshToken: 'refresh-1' });
    expect([session.user(), session.accessToken]).toEqual([null, null]);
    await vi.waitFor(() => expect(router.url).toBe('/sign-in'));
  });
});
