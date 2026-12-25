import {
  HttpBackend,
  HttpErrorResponse,
  HttpEvent,
  HttpRequest,
  HttpResponse,
} from '@angular/common/http';
import { Injectable, Provider } from '@angular/core';
import { defer, delay, Observable, of, throwError } from 'rxjs';
import {
  Employee,
  EmployeeChanges,
  NewEmployee,
  NewRun,
  Role,
  RunDetails,
  TokenResponse,
  User,
} from '../app/data/models';
import { EMPLOYEES, PAYSLIPS, RUNS } from './sample-data';

// The payroll API, small and in memory, for the tests. It takes the place of
// the network (HttpBackend), so everything else in the portal is the real
// thing: HttpClient, the interceptor, the services and the pages.
@Injectable()
export class FakeApi implements HttpBackend {
  // Every request that got here, as 'GET /api/runs'
  readonly asked: string[] = [];
  // false: answer without a token too (for the tests before TODO 9)
  checksTokens = true;
  // true: no answer at all, as when the network is gone
  offline = false;
  // Week 14: what the portal told us about a mistake of its own
  lastReport: HttpRequest<unknown> | null = null;

  static readonly people: Record<string, User> = {
    'amina.hr': { userName: 'amina.hr', roles: ['HR'], staffId: null },
    'tunde.pay': { userName: 'tunde.pay', roles: ['Payroll'], staffId: null },
    'amaka.self': {
      userName: 'amaka.self', roles: ['Employee'], staffId: 'SF001',
    },
  };

  // Week 13: this API's own staff and runs - a test can change them
  employees: Employee[] = [...EMPLOYEES];
  runs: RunDetails[] = [...RUNS];
  // The next POST or PUT (not of /auth) gets this "no" instead
  refusal: { status: number; problem: unknown } | null = null;

  private count = 0;
  private readonly access = new Map<string, User>();
  private readonly refresh = new Map<string, User>();

  // What signing in gives, without the page
  issue(user: User): TokenResponse {
    this.count++;
    const tokens = {
      accessToken: `access-${this.count}`,
      tokenType: 'Bearer',
      expiresIn: 900,
      refreshToken: `refresh-${this.count}`,
      refreshExpires: '2027-04-07T09:00:00+01:00',
    };
    this.access.set(tokens.accessToken, user);
    this.refresh.set(tokens.refreshToken, user);
    return tokens;
  }

  // Fifteen minutes later: no access token is good any more
  expireAccessTokens(): void {
    this.access.clear();
  }

  // Seven days later, or an administrator: the refresh tokens too
  endSessions(): void {
    this.access.clear();
    this.refresh.clear();
  }

  handle(request: HttpRequest<unknown>): Observable<HttpEvent<unknown>> {
    return defer(() => {
      this.asked.push(`${request.method} ${request.urlWithParams}`);
      return this.offline ? this.fail(request, 0, null) : this.answer(request);
    }).pipe(delay(1));
  }

  private answer(
    request: HttpRequest<unknown>,
  ): Observable<HttpEvent<unknown>> {
    const path = request.url.replace(/^\/api/, '');
    const body = (request.body ?? {}) as Record<string, string>;
    if (path === '/auth/sign-in') {
      const known = FakeApi.people[body['userName']];
      return known && body['password'] === 'right-password'
        ? this.ok(this.issue(known))
        : this.fail(request, 401, {
            title: 'Wrong user name or password', code: 'signin.failed',
          });
    }
    if (path === '/auth/refresh') {
      const owner = this.refresh.get(body['refreshToken']);
      this.refresh.delete(body['refreshToken']); // works once
      return owner
        ? this.ok(this.issue(owner))
        : this.fail(request, 401, {
            title: 'The refresh token is not valid: sign in again',
            code: 'refresh.invalid',
          });
    }
    if (path === '/auth/sign-out') {
      this.refresh.delete(body['refreshToken']);
      return this.ok(null);
    }
    const token = request.headers.get('Authorization')?.replace('Bearer ', '');
    const user = this.access.get(token ?? '');
    if (this.checksTokens && !user) {
      return this.fail(request, 401, { title: 'Unauthorized' });
    }
    if (path === '/auth/me') {
      return this.ok(user);
    }
    if (path === '/client-errors') {
      this.lastReport = request;
      return this.ok(null);
    }
    const role = this.checksTokens ? user?.roles[0] : undefined;
    const need = this.rolesFor(path, request.method);
    if (role && !need.includes(role)) {
      return this.fail(request, 403, { title: 'Forbidden' });
    }
    return this.data(request, path, user);
  }

  private rolesFor(path: string, method: string): Role[] {
    if (path.startsWith('/employees') && method !== 'GET') {
      return ['HR'];
    }
    if (path.startsWith('/me/')) {
      return ['Employee'];
    }
    return path.startsWith('/runs') || path.endsWith('/payslips')
      ? ['Payroll']
      : ['HR', 'Payroll'];
  }

  private data(
    request: HttpRequest<unknown>, path: string, user: User | undefined,
  ): Observable<HttpEvent<unknown>> {
    const [, area, key, more] = path.split('/');
    if (request.method !== 'GET') {
      if (this.refusal) {
        const { status, problem } = this.refusal;
        this.refusal = null;
        return this.fail(request, status, problem);
      }
      return area === 'runs'
        ? this.pay(request.body as NewRun)
        : request.method === 'POST'
          ? this.hire(request, request.body as NewEmployee)
          : this.change(key, request.body as EmployeeChanges);
    }
    if (area === 'me') {
      return this.ok(PAYSLIPS[user?.staffId ?? 'SF001']);
    }
    if (area === 'departments') {
      return this.ok([...new Set(EMPLOYEES.map((e) => e.department))].sort());
    }
    if (area === 'runs') {
      const run = this.runs.find((r) => r.totals.month === key);
      if (key === undefined) {
        return this.ok(this.runs.map((r) => r.totals));
      }
      if (key === 'next') {
        return this.ok({
          month: '2027-04',
          days: 30,
          casuals: this.employees
            .filter((e) => e.kind === 'Daily' && !e.exitDate)
            .sort((a, b) => a.staffId.localeCompare(b.staffId))
            .map(({ staffId, name, department }) =>
              ({ staffId, name, department })),
        });
      }
      return run ? this.ok(run) : this.fail(request, 404, {
        title: `${key} has not been paid`, code: 'run.notFound',
      });
    }
    if (key === undefined) {
      return this.ok(this.list(request));
    }
    const person = this.employees.find((e) => e.staffId === key);
    if (!person) {
      return this.fail(request, 404, {
        title: `Nobody has the staff id ${key}`, code: 'employee.notFound',
      });
    }
    return this.ok(more ? (PAYSLIPS[person.staffId] ?? []) : person);
  }

  // The three questions that change something
  private hire(request: HttpRequest<unknown>, person: NewEmployee) {
    if (this.employees.some((e) => e.staffId === person.staffId)) {
      return this.fail(request, 409, {
        title: `there is already an employee ${person.staffId}`,
        code: 'employee.exists',
      });
    }
    const { salary, dailyRate, ...rest } = person;
    const added: Employee = {
      ...rest,
      status: 'Active',
      exitDate: null,
      pay: salary
        ? {
            basis: 'monthly', effectiveFrom: rest.hireDate,
            amount: salary.basic + salary.housing + salary.transport
              + salary.other,
            joinsNhf: salary.joinsNhf,
          }
        : {
            basis: 'daily', effectiveFrom: rest.hireDate,
            amount: dailyRate ?? 0, joinsNhf: null,
          },
    };
    this.employees.push(added);
    return this.ok(added);
  }

  private change(staffId: string, changes: EmployeeChanges) {
    this.employees = this.employees.map((e) =>
      e.staffId === staffId ? { ...e, ...changes } : e);
    return this.ok(null);
  }

  private pay(run: NewRun) {
    // March again, with another name: the sums are the real API's business
    const march = RUNS[RUNS.length - 1];
    const paid = { ...march, totals: { ...march.totals, month: run.month } };
    this.runs.push(paid);
    return this.ok(paid);
  }

  private list(request: HttpRequest<unknown>) {
    const text = (request.params.get('search') ?? '').toLowerCase();
    const department = request.params.get('department');
    const page = Number(request.params.get('page') ?? 1);
    const pageSize = Number(request.params.get('pageSize') ?? 10);
    const found = this.employees.filter(
      (e) =>
        (e.name.toLowerCase().includes(text) ||
          e.staffId.toLowerCase().includes(text)) &&
        (!department || e.department === department),
    );
    return {
      items: found.slice((page - 1) * pageSize, page * pageSize),
      page,
      pageSize,
      totalCount: found.length,
      totalPages: Math.max(1, Math.ceil(found.length / pageSize)),
    };
  }

  private ok(body: unknown): Observable<HttpEvent<unknown>> {
    return of(new HttpResponse({ status: 200, body }));
  }

  private fail(
    request: HttpRequest<unknown>, status: number, error: unknown,
  ): Observable<never> {
    return throwError(() =>
      new HttpErrorResponse({ status, error, url: request.url }));
  }
}

// In a test: providers: [...appConfig.providers, ...provideFakeApi()]
export function provideFakeApi(): Provider[] {
  return [FakeApi, { provide: HttpBackend, useExisting: FakeApi }];
}
