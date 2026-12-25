import { HttpErrorResponse } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_URL } from './api-url';
import { PayrollApi } from './payroll-api';
import { explain } from './problem';

// Thursday: the right question, and what a person reads when it fails

function setUp(url?: string) {
  TestBed.configureTestingModule({
    providers: [
      provideHttpClientTesting(),
      ...(url ? [{ provide: API_URL, useValue: url }] : []),
    ],
  });
  const http = TestBed.inject(HttpTestingController);
  return {
    http,
    api: TestBed.inject(PayrollApi),
    // The address of the one request that was sent
    sent: () => http.expectOne(() => true).request.urlWithParams,
  };
}

describe('PayrollApi', () => {
  it('sends nothing until somebody subscribes', () => {
    const { api, http, sent } = setUp();
    const question = api.departments();
    http.expectNone(() => true);
    question.subscribe();
    expect(sent()).toBe('/api/departments');
  });

  it('asks for one page of eight', () => {
    const { api, sent } = setUp();
    api.employees({ search: '', department: '', page: 2 }).subscribe();
    expect(sent()).toBe('/api/employees?page=2&pageSize=8');
  });

  it('sends the search and the department, safely', () => {
    const { api, sent } = setUp();
    api.employees({ search: ' a&b ', department: 'HR', page: 1 }).subscribe();
    expect(sent())
      .toBe('/api/employees?page=1&pageSize=8&search=a%26b&department=HR');
  });

  it('asks for one person, their payslips, and one month', () => {
    const { api, http } = setUp();
    api.employee('SF001').subscribe();
    api.payslips('sf001').subscribe(); // small letters in our address
    api.run('2027-03').subscribe();
    http.expectOne('/api/employees/SF001');
    http.expectOne('/api/employees/SF001/payslips');
    http.expectOne('/api/runs/2027-03');
  });

  it('asks where API_URL says', () => {
    const { api, sent } = setUp('https://payroll.example.com/api');
    api.runs().subscribe();
    expect(sent()).toBe('https://payroll.example.com/api/runs');
  });
});

describe('explain: an error in words', () => {
  const failed = (status: number, error: unknown = null) =>
    explain(new HttpErrorResponse({ status, error }));

  it('uses the sentence of our own API when there is one', () => {
    expect(failed(401, {
      title: 'Wrong user name or password', code: 'signin.failed',
    })).toBe('Wrong user name or password');
  });

  it('has its own words for the rest', () => {
    expect(failed(403, { title: 'Forbidden' }))
      .toBe('Your role may not see this.');
    expect(failed(0)).toContain('Check your connection');
    expect(failed(500, 'Error occurred while trying to proxy'))
      .toContain('The payroll API has a problem');
  });

  it('does not show what a program error says', () => {
    expect(explain(new Error('x is undefined')))
      .toBe('Something went wrong in this page.');
  });
});

describe('PayrollApi, changing something', () => {
  const person = { name: 'Amaka Obi', department: 'Sales', annualRent: 0 };

  it('sends the person: POST for a new one, PUT for a change', () => {
    const { api, http } = setUp();
    api.addEmployee({ ...person, staffId: 'SF015', kind: 'Daily',
      hireDate: '2027-04-12', dailyRate: 6_500 }).subscribe();
    api.updateEmployee('sf001', person).subscribe();
    const post = http.expectOne('/api/employees').request;
    const put = http.expectOne('/api/employees/SF001').request;
    expect([post.method, put.method]).toEqual(['POST', 'PUT']);
    expect(put.body).toEqual(person);
  });

  it('asks for the next month, and pays it', () => {
    const { api, http } = setUp();
    api.nextRun().subscribe();
    api.payMonth({ month: '2027-04', timesheets: [] }).subscribe();
    http.expectOne('/api/runs/next');
    const { method, body } = http.expectOne('/api/runs').request;
    expect([method, body])
      .toEqual(['POST', { month: '2027-04', timesheets: [] }]);
  });

  it('takes a 404 as "that staff id is free"', () => {
    const { api, http } = setUp();
    const answers: unknown[] = [];
    for (const id of ['SF015', 'SF001', 'SF002']) {
      api.isStaffIdFree(id).subscribe({
        next: (free) => answers.push(free),
        error: () => answers.push('error'),
      });
    }
    http.expectOne('/api/employees/SF015')
      .flush(null, { status: 404, statusText: 'Not Found' });
    http.expectOne('/api/employees/SF001').flush({ staffId: 'SF001' });
    http.expectOne('/api/employees/SF002')
      .flush(null, { status: 500, statusText: 'Broken' });
    expect(answers).toEqual([true, false, 'error']);
  });
});
