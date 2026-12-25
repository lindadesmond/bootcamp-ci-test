import { inject } from '@angular/core';
import {
  CanActivateFn,
  CanMatchFn,
  RedirectFunction,
  Router,
} from '@angular/router';
import { Session } from '../auth/session';
import { parseMonth } from '../data/parse';

// Like {id:length(5)} in Week 9's MVC routes: "is this route meant for this
// address?" No: the router tries the next route, and ends at 'not found'.
// The segments are the address in pieces: ['employees', 'SF001'].
export const staffIdMatches: CanMatchFn = (_route, segments) =>
  /^(SF|CW)\d{3}$/i.test(segments[1].path);

export const monthMatches: CanMatchFn = (_route, segments) =>
  parseMonth(segments[1].path).ok;

// May this person open the page? Not signed in: to the sign-in page, which
// brings them back. Another role: "not for your role". The CODE of the page
// is open to everybody all the same; what guards the DATA is the API.
export function allow(
  what: keyof ReturnType<Session['can']>,
): CanActivateFn {
  return (_route, state) => {
    const session = inject(Session);
    const router = inject(Router);
    if (session.user() === null) {
      return router.createUrlTree(['/sign-in'], {
        queryParams: { returnUrl: state.url },
      });
    }
    return session.can()[what] || router.createUrlTree(['/not-allowed']);
  };
}

// The empty address: where this person's work starts
export const home: RedirectFunction = () => {
  const session = inject(Session);
  if (session.user() === null) {
    return '/sign-in';
  }
  return session.can().ownPay ? '/my-payslips' : '/employees';
};
