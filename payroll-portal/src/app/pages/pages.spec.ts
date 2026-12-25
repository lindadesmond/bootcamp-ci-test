import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Type } from '@angular/core';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { Session } from '../auth/session';
import { EmployeePage } from './employee-page';
import { EmployeesPage } from './employees-page';
import { MyPayslipsPage } from './my-payslips-page';

// Thursday: pages that ask the API. The fake one does not look at tokens
// yet: that is Friday.

async function open<T>(
  page: Type<T>, who = 'tunde.pay', inputs: Record<string, unknown> = {},
) {
  TestBed.configureTestingModule({
    providers: [...provideFakeApi(), provideRouter([])],
  });
  const api = TestBed.inject(FakeApi);
  api.checksTokens = false;
  TestBed.inject(Session)
    .start(FakeApi.people[who], api.issue(FakeApi.people[who]));
  const fixture = TestBed.createComponent(page);
  const give = async (name: string, value: unknown) => {
    fixture.componentRef.setInput(name, value);
    await fixture.whenStable();
  };
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const text = (selector: string) =>
    root.querySelector(selector)?.textContent?.trim();
  const change = (id: string, value: string, event: string) => {
    const box = root.querySelector<HTMLInputElement>(id);
    if (box) {
      box.value = value;
      box.dispatchEvent(new Event(event));
    }
  };
  return {
    api, give, text,
    all: (selector: string) => root.querySelectorAll(selector).length,
    lists: () => api.asked.filter((a) => a.includes('/api/employees?')),
    type: (value: string) => change('#text', value, 'input'),
    async choose(value: string) {
      change('#department', value, 'change');
      await fixture.whenStable();
    },
    async click(selector: string) {
      root.querySelector<HTMLElement>(selector)?.click();
      await fixture.whenStable();
    },
    // Longer than the pause we wait for after the last key
    async pause() {
      await new Promise((done) => setTimeout(done, 350));
      await fixture.whenStable();
    },
  };
}

describe('EmployeesPage', () => {
  it('shows the first eight of twenty', async () => {
    const page = await open(EmployeesPage);
    expect([page.text('#count'), page.all('tbody tr'),
      page.text('app-pager span')])
      .toEqual(['20 employees', 8, 'Page 1 of 3']);
  });

  it('asks the API for the next page', async () => {
    const page = await open(EmployeesPage);
    await page.click('app-pager button:last-child');
    expect(page.text('app-pager span')).toBe('Page 2 of 3');
    expect(page.lists().length).toBe(2);
  });

  it('asks once for a word typed quickly', async () => {
    const page = await open(EmployeesPage);
    for (const text of ['a', 'am', 'ama', 'amak']) {
      page.type(text);
    }
    await page.pause();
    expect(page.text('#count')).toBe('1 employee');
    expect(page.lists().length).toBe(2); // everybody, then 'amak'
  });

  it('starts a new search at page 1, with one question', async () => {
    const page = await open(EmployeesPage);
    await page.click('app-pager button:last-child');
    page.type('sf');
    await page.pause();
    expect([page.text('#count'), page.text('app-pager span')])
      .toEqual(['13 employees', 'Page 1 of 2']);
    expect(page.lists().length).toBe(3);
  });

  it('filters by department', async () => {
    const page = await open(EmployeesPage);
    await page.choose('Warehouse');
    expect(page.text('#count')).toBe('7 employees');
  });

  it('says so when it fails, and can try again', async () => {
    const page = await open(EmployeesPage);
    page.api.offline = true;
    await page.choose('HR');
    expect(page.text('[role=alert]')).toContain('Check your connection');
    page.api.offline = false;
    await page.click('#again');
    expect(page.text('#count')).toBe('2 employees');
  });
});

describe('EmployeePage', () => {
  it('shows a person and, for Payroll, the payslips', async () => {
    const page = await open(EmployeePage, 'tunde.pay', { staffId: 'SF001' });
    expect([page.text('h1'), page.text('#pay'), page.text('#total-net')])
      .toEqual(['Amaka Obi SF001', '₦420,000.00 a month', '₦1,007,805.00']);
  });

  it('does not ask for payslips when HR looks', async () => {
    const page = await open(EmployeePage, 'amina.hr', { staffId: 'SF001' });
    expect(page.text('h1')).toBe('Amaka Obi SF001');
    expect(page.api.asked).toEqual(['GET /api/employees/SF001']);
  });

  it('asks again when the staff id changes', async () => {
    const page = await open(EmployeePage, 'tunde.pay', { staffId: 'SF001' });
    await page.give('staffId', 'CW002');
    expect(page.text('h1')).toBe('Aisha Danjuma CW002');
  });

  it('says so when nobody has the staff id', async () => {
    const page = await open(EmployeePage, 'amina.hr', { staffId: 'SF999' });
    expect(page.text('[role=alert]')).toBe('Nobody has the staff id SF999');
  });
});

describe('MyPayslipsPage', () => {
  it('asks for "mine", without saying whose', async () => {
    const page = await open(MyPayslipsPage, 'amaka.self');
    expect(page.api.asked).toEqual(['GET /api/me/payslips']);
    expect(page.all('#payslips tbody tr')).toBe(3);
  });
});
