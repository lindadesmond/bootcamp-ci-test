import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { FakeApi, provideFakeApi } from '../testing/fake-api';
import { App } from './app';
import { appConfig } from './app.config';
import { Session } from './auth/session';

// The whole portal, going from address to address. Only the API is not real.

async function open(address: string, who?: keyof typeof FakeApi.people) {
  TestBed.configureTestingModule({
    providers: [...appConfig.providers, ...provideFakeApi()],
  });
  const api = TestBed.inject(FakeApi);
  if (who) {
    const person = FakeApi.people[who];
    TestBed.inject(Session).start(person, api.issue(person));
  }
  const fixture = TestBed.createComponent(App);
  const router = TestBed.inject(Router);
  const page = fixture.nativeElement as HTMLElement;
  const goTo = async (url: string) => {
    await router.navigateByUrl(url).catch(() => false);
    await fixture.whenStable();
  };
  await goTo(address);
  return {
    api, page, goTo,
    h1: () => page.querySelector('main h1')?.textContent?.trim(),
    text: (s: string) => page.querySelector(s)?.textContent?.trim(),
    menu: () => [...page.querySelectorAll('header nav a')]
      .map((a) => a.textContent?.trim()),
    address: () => TestBed.inject(Location).path(),
    tab: () => TestBed.inject(Title).getTitle(),
    async click(selector: string) {
      page.querySelector<HTMLElement>(selector)?.click();
      await fixture.whenStable();
    },
    async signIn(userName: string, password: string) {
      const fill = (id: string, value: string) => {
        const box = page.querySelector<HTMLInputElement>(id);
        if (box) {
          box.value = value;
        }
      };
      fill('#user-name', userName);
      fill('#password', password);
      page.querySelector('form')
        ?.dispatchEvent(new Event('submit', { cancelable: true }));
      await fixture.whenStable();
      await fixture.whenStable(); // the next page has its own questions
    },
  };
}

describe('the header', () => {
  it('has no menu before you sign in', async () => {
    const portal = await open('/sign-in');
    expect([portal.h1(), portal.menu().length, portal.text('#who')])
      .toEqual(['Sign in', 0, undefined]);
  });

  it('says who you are, with a menu for your role', async () => {
    const portal = await open('/not-allowed', 'amina.hr');
    expect(portal.text('#who')).toBe('amina.hr (HR)');
    expect(portal.menu()).toEqual(['Employees']);
  });

  it('is another menu for Payroll', async () => {
    expect((await open('/not-allowed', 'tunde.pay')).menu())
      .toEqual(['Employees', 'Pay runs']);
  });

  it('and another for an employee', async () => {
    expect((await open('/not-allowed', 'amaka.self')).menu())
      .toEqual(['My payslips']);
  });
});

describe('the guards', () => {
  it('ask you to sign in, and remember where you were going', async () => {
    expect((await open('/runs/2027-03')).address())
      .toBe('/sign-in?returnUrl=%2Fruns%2F2027-03');
  });

  it('refuse a page of another role', async () => {
    const portal = await open('/runs', 'amina.hr');
    const answers = [portal.h1()];
    await portal.goTo('/my-payslips');
    answers.push(portal.h1());
    expect(answers).toEqual(['Not for your role', 'Not for your role']);
  });

  it('send everybody to where their work starts', async () => {
    const portal = await open('/', 'amaka.self');
    expect(portal.address()).toBe('/my-payslips');
  });

  it('send you to the sign-in page from the empty address', async () => {
    expect((await open('/')).address()).toBe('/sign-in');
  });

  it('still know what is no address at all', async () => {
    const portal = await open('/runs/2027-13', 'tunde.pay');
    expect(portal.h1()).toBe('There is no page here');
  });
});

describe('the sign-in page', () => {
  it('shows the sentence of the API for a wrong password', async () => {
    const portal = await open('/sign-in');
    await portal.signIn('amina.hr', 'a-guess');
    expect(portal.text('[role=alert]')).toBe('Wrong user name or password');
  });

  it('goes on to the page you wanted', async () => {
    const portal = await open('/runs/2027-03');
    await portal.signIn('tunde.pay', 'right-password');
    expect([portal.address(), portal.h1(), portal.tab()])
      .toEqual(['/runs/2027-03', 'March 2027', 'March 2027 | Sahel payroll']);
  });
});

describe('signed in, with an API that looks at tokens', () => {
  it('shows live data', async () => {
    const portal = await open('/runs/2027-03', 'tunde.pay');
    expect(portal.text('#net')).toBe('₦9,136,895.08');
  });

  it('goes on quietly after fifteen minutes', async () => {
    const portal = await open('/runs', 'tunde.pay');
    portal.api.expireAccessTokens();
    await portal.click('a[href="/runs/2027-03"]');
    expect(portal.text('#net')).toBe('₦9,136,895.08');
    expect(portal.api.asked.filter((a) => a.includes('refresh')).length)
      .toBe(1);
  });

  it('asks you to sign in when the session is over', async () => {
    const portal = await open('/runs', 'tunde.pay');
    portal.api.endSessions();
    await portal.click('a[href="/runs/2027-03"]');
    expect([portal.h1(), portal.menu().length]).toEqual(['Sign in', 0]);
  });

  it('forgets everything when you sign out', async () => {
    const portal = await open('/runs', 'tunde.pay');
    await portal.click('#sign-out');
    await portal.goTo('/runs');
    expect([portal.h1(), portal.text('#who')])
      .toEqual(['Sign in', undefined]);
    expect(portal.api.asked).toContain('POST /api/auth/sign-out');
  });
});
