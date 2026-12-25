import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { App } from '../app';
import { appConfig } from '../app.config';
import { Session } from '../auth/session';

// The forms, filled in the way a person does it: type, leave the box, click

async function open(address: string, who: 'amina.hr' | 'tunde.pay') {
  TestBed.configureTestingModule({
    providers: [...appConfig.providers, ...provideFakeApi()],
  });
  const api = TestBed.inject(FakeApi);
  const person = FakeApi.people[who];
  TestBed.inject(Session).start(person, api.issue(person));
  const sent: { method: string; body: unknown }[] = [];
  const handle = api.handle.bind(api);
  api.handle = (request) => {
    if (request.method !== 'GET') {
      sent.push({ method: request.method, body: request.body });
    }
    return handle(request);
  };
  const fixture = TestBed.createComponent(App);
  const page = fixture.nativeElement as HTMLElement;
  const settle = async (ms = 20) => {
    await fixture.whenStable();
    await new Promise((done) => setTimeout(done, ms));
    await fixture.whenStable();
  };
  const goTo = async (url: string) => {
    await TestBed.inject(Router).navigateByUrl(url);
    await settle();
  };
  await goTo(address);
  const box = (selector: string) =>
    page.querySelector<HTMLInputElement>(selector);
  return {
    api, page, sent, box, goTo, settle,
    address: () => TestBed.inject(Location).path(),
    text: (s: string) => page.querySelector(s)?.textContent?.trim(),
    errors: () => [...page.querySelectorAll('app-field-error')]
      .map((e) => e.textContent?.trim()).filter((t) => t),
    async type(values: Record<string, string | number>) {
      for (const [selector, value] of Object.entries(values)) {
        const b = box(selector);
        if (b) {
          b.value = String(value);
          b.dispatchEvent(new Event(b.tagName === 'SELECT'
            ? 'change' : 'input'));
          b.dispatchEvent(new Event('blur'));
        }
      }
      await settle();
    },
    async click(selector: string) {
      box(selector)?.click();
      await settle();
    },
    async submit(times = 1) {
      for (let i = 0; i < times; i++) {
        page.querySelector('main form')
          ?.dispatchEvent(new Event('submit', { cancelable: true }));
      }
      await settle();
    },
  };
}

describe('editing an employee', () => {
  it('starts with what the API knows', async () => {
    const form = await open('/employees/SF001/edit', 'amina.hr');
    expect(['#name', '#department', '#annual-rent']
      .map((id) => form.box(id)?.value))
      .toEqual(['Amaka Obi', 'Finance', '1800000']);
  });

  it('sends all three, and goes back to the person', async () => {
    const form = await open('/employees/SF001/edit', 'amina.hr');
    await form.type({ '#name': ' Amaka Obi-Eze ', '#department': 'Sales' });
    await form.submit();
    expect(form.sent).toEqual([{
      method: 'PUT',
      body: { name: 'Amaka Obi-Eze', department: 'Sales',
        annualRent: 1_800_000 },
    }]);
    expect([form.address(), form.text('main h1')])
      .toEqual(['/employees/SF001', 'Amaka Obi-Eze SF001']);
  });

  it('sends nothing while something is wrong', async () => {
    const form = await open('/employees/SF001/edit', 'amina.hr');
    await form.type({ '#annual-rent': -5 });
    await form.submit();
    expect([form.sent.length, form.address()])
      .toEqual([0, '/employees/SF001/edit']);
    await form.type({ '#annual-rent': 0 });
    await form.submit();
    expect(form.sent.length).toBe(1);
  });

  it('has no form for somebody who left', async () => {
    const form = await open('/employees/SF006/edit', 'amina.hr');
    expect(form.text('#left')).toContain('left on 2027-01-15');
    expect(form.box('#name')).toBeNull();
  });
});

describe('FieldError', () => {
  it('waits until the person has been in the box', async () => {
    const form = await open('/employees/SF001/edit', 'amina.hr');
    const name = form.box('#name')!;
    name.value = '';
    name.dispatchEvent(new Event('input'));
    await form.settle();
    const typing = form.errors();
    name.dispatchEvent(new Event('blur'));
    await form.settle();
    expect([typing, form.errors()]).toEqual([[], ['Fill this in']]);
  });

  it('shows every problem when the form is sent', async () => {
    const form = await open('/employees/SF001/edit', 'amina.hr');
    await form.type({ '#name': 'A', '#annual-rent': '' });
    await form.submit();
    expect(form.errors()).toEqual(['At least 2 characters', 'Fill this in']);
  });
});

const NEW = {
  '#staff-id': 'SF015', '#name': 'Bola Ige', '#department': 'Sales',
  '#hire-date': '2027-04-12',
};

describe('adding an employee', () => {
  it('sends a salary, and no daily rate', async () => {
    const form = await open('/employees/new', 'amina.hr');
    await form.type({ ...NEW, '#basic': 100_000, '#housing': 40_000 });
    await form.settle(350);
    await form.submit();
    expect(form.sent[0]?.body).toEqual({
      staffId: 'SF015', name: 'Bola Ige', department: 'Sales',
      hireDate: '2027-04-12', annualRent: 0, kind: 'Salaried',
      salary: { basic: 100_000, housing: 40_000, transport: 0, other: 0,
        joinsNhf: false },
    });
    expect(form.address()).toBe('/employees/SF015');
  });

  it('sends a daily rate, and no salary', async () => {
    const form = await open('/employees/new', 'amina.hr');
    await form.click('#daily');
    expect(form.box('#basic')).toBeNull();
    await form.type({ ...NEW, '#staff-id': 'CW008', '#daily-rate': 6_500 });
    await form.settle(350);
    await form.submit();
    expect(form.sent[0]?.body).toEqual({
      staffId: 'CW008', name: 'Bola Ige', department: 'Sales',
      hireDate: '2027-04-12', annualRent: 0, kind: 'Daily',
      dailyRate: 6_500,
    });
  });

  it('says what is missing, and sends nothing', async () => {
    const form = await open('/employees/new', 'amina.hr');
    await form.submit();
    expect(form.sent).toEqual([]);
    // Staff id, first day, name, department, basic
    expect(form.errors()).toEqual(Array(5).fill('Fill this in'));
  });

  it('knows the minimum wage', async () => {
    const form = await open('/employees/new', 'amina.hr');
    await form.type({ ...NEW, '#basic': 50_000, '#housing': 10_000 });
    await form.settle(350);
    await form.submit();
    expect(form.sent.length).toBe(0);
    expect(form.text('#salary-error')).toBe('₦60,000.00 a month is less ' +
      'than the minimum wage, ₦70,000.00');
  });

  it('says that a staff id is taken', async () => {
    const form = await open('/employees/new', 'amina.hr');
    await form.type({ '#staff-id': 'SF001' });
    await form.settle(350);
    expect(form.text('#staff-id-error'))
      .toBe("SF001 is already somebody's staff id");
  });

  it('waits for that answer when the button is quicker', async () => {
    const form = await open('/employees/new', 'amina.hr');
    await form.type({ ...NEW, '#staff-id': 'SF001', '#basic': 100_000 });
    await form.submit(); // the pause of 300 ms is not over
    await form.settle(350);
    expect(form.sent).toEqual([]);
    expect(form.api.asked).toContain('GET /api/employees/SF001');
    expect(form.box('main button[type=submit]')?.disabled).toBe(false);
  });

  it('puts the "no" of the API next to its box', async () => {
    const form = await open('/employees/new', 'amina.hr');
    await form.type({ ...NEW, '#basic': 100_000 });
    await form.settle(350);
    form.api.refusal = { status: 409, problem: {
      title: 'the hire date must be after 2027-03-31', code: 'month.paid',
    } };
    await form.submit();
    expect(form.text('#hire-date-error'))
      .toBe('The hire date must be after 2027-03-31');
    expect(form.text('[role=alert]')).toBeUndefined();
  });

  it('is not for Payroll', async () => {
    const form = await open('/employees/new', 'tunde.pay');
    expect(form.text('main h1')).toBe('Not for your role');
  });
});

describe('the notice', () => {
  it('is on the next page, and can be closed', async () => {
    const form = await open('/employees/SF001/edit', 'amina.hr');
    await form.submit();
    expect(form.text('#notice')).toContain('Saved the changes to SF001');
    await form.click('#notice button');
    expect(form.box('#notice')).toBeNull();
  });
});

describe('paying a month', () => {
  const fill = async (days: (number | string)[]) => {
    const form = await open('/runs/new', 'tunde.pay');
    const boxes = [...form.page
      .querySelectorAll<HTMLInputElement>('#timesheets input')];
    days.forEach((d, i) => {
      boxes[i].value = String(d);
      boxes[i].dispatchEvent(new Event('input'));
      boxes[i].dispatchEvent(new Event('blur'));
    });
    await form.settle();
    return form;
  };

  it('has a row for each casual worker of the month', async () => {
    const form = await open('/runs/new', 'tunde.pay');
    expect(form.text('main h1')).toBe('Pay April 2027');
    expect([...form.page.querySelectorAll('#timesheets tbody tr')]
      .map((r) => r.querySelector('td')?.textContent))
      .toEqual(['CW001', 'CW002', 'CW003', 'CW006', 'CW007']);
  });

  it('adds the days up while you type', async () => {
    expect((await fill([20, 18, 22])).text('#total-days')).toBe('60');
  });

  it('knows how many days April has', async () => {
    const form = await fill([31, -1, 2.5, '', 30]);
    expect(form.errors()).toEqual(['Not more than 30', 'Not less than 0',
      'Whole days only', 'Fill this in']);
  });

  it('wants to hear that you have checked', async () => {
    const form = await fill([20, 20, 20, 20, 0]);
    await form.submit();
    expect([form.sent.length, form.text('#checked-error')])
      .toEqual([0, 'Please confirm']);
  });

  it('pays, once, however often you click', async () => {
    const form = await fill([20, 18, 22, 20, 0]);
    await form.click('#checked');
    await form.submit(3);
    expect(form.sent).toEqual([{ method: 'POST', body: {
      month: '2027-04',
      timesheets: [
        { staffId: 'CW001', daysWorked: 20 },
        { staffId: 'CW002', daysWorked: 18 },
        { staffId: 'CW003', daysWorked: 22 },
        { staffId: 'CW006', daysWorked: 20 },
        { staffId: 'CW007', daysWorked: 0 },
      ],
    } }]);
    expect(form.address()).toBe('/runs/2027-04');
  });

  it('can try again after a "no"', async () => {
    const form = await fill([20, 18, 22, 20, 0]);
    await form.click('#checked');
    form.api.refusal = { status: 409, problem: {
      title: 'April 2027 has already been paid', code: 'run.paid',
    } };
    await form.submit();
    expect(form.text('[role=alert]'))
      .toBe('April 2027 has already been paid');
    await form.submit();
    expect([form.sent.length, form.address()]).toEqual([2, '/runs/2027-04']);
  });

  it('is in the list of runs at once', async () => {
    const form = await open('/runs', 'tunde.pay');
    const before = form.page.querySelectorAll('main a[href^="/runs/2027"]');
    await form.goTo('/runs/new');
    for (const b of form.page
      .querySelectorAll<HTMLInputElement>('#timesheets input')) {
      b.value = '20';
      b.dispatchEvent(new Event('input'));
    }
    await form.click('#checked');
    await form.submit();
    await form.goTo('/runs');
    const after = form.page.querySelectorAll('main a[href^="/runs/2027"]');
    expect([before.length, after.length]).toEqual([3, 4]);
    expect(form.api.asked.filter((a) => a === 'GET /api/runs').length)
      .toBe(1);
  });
});
