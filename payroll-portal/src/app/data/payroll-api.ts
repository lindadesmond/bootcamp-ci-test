import {
  HttpClient,
  HttpErrorResponse,
  HttpParams,
} from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, throwError } from 'rxjs';
import { API_URL } from './api-url';
import {
  Employee,
  EmployeeChanges,
  EmployeeListItem,
  MonthTotals,
  NewEmployee,
  NewRun,
  NextRun,
  PagedResponse,
  Payslip,
  RunDetails,
} from './models';

export interface EmployeeQuery {
  search: string;
  department: string; // '' = all
  page: number;
}

export const PAGE_SIZE = 8;

// The questions the portal asks the payroll API, in one place. A method
// gives an Observable: a question that is ready, but NOT sent until somebody
// subscribes. The <T> after get is a promise to TypeScript about the JSON;
// nobody checks it while the program runs.
@Injectable({ providedIn: 'root' })
export class PayrollApi {
  private readonly http = inject(HttpClient);
  private readonly url = inject(API_URL);

  employees(query: EmployeeQuery): Observable<PagedResponse<EmployeeListItem>> {
    // HttpParams writes ?search=a%26b for 'a&b'. It never changes: set()
    // gives a NEW one.
    let params = new HttpParams()
      .set('page', query.page)
      .set('pageSize', PAGE_SIZE);
    if (query.search.trim() !== '') {
      params = params.set('search', query.search.trim());
    }
    if (query.department !== '') {
      params = params.set('department', query.department);
    }
    return this.http.get<PagedResponse<EmployeeListItem>>(
      `${this.url}/employees`, { params });
  }

  employee(staffId: string): Observable<Employee> {
    return this.http.get<Employee>(this.person(staffId));
  }

  payslips(staffId: string): Observable<Payslip[]> {
    return this.http.get<Payslip[]>(`${this.person(staffId)}/payslips`);
  }

  // Whose? The API reads the staff id from the token, not from us
  myPayslips(): Observable<Payslip[]> {
    return this.http.get<Payslip[]>(`${this.url}/me/payslips`);
  }

  departments(): Observable<string[]> {
    return this.http.get<string[]>(`${this.url}/departments`);
  }

  runs(): Observable<MonthTotals[]> {
    return this.http.get<MonthTotals[]>(`${this.url}/runs`);
  }

  run(month: string): Observable<RunDetails> {
    return this.http.get<RunDetails>(
      `${this.url}/runs/${encodeURIComponent(month)}`);
  }

  // ---- Week 13: questions that change something ----

  // 201 Created: the new person in the answer
  addEmployee(person: NewEmployee): Observable<Employee> {
    return this.http.post<Employee>(`${this.url}/employees`, person);
  }

  // 204 No Content: nothing in the answer
  updateEmployee(staffId: string, changes: EmployeeChanges): Observable<void> {
    return this.http.put<void>(this.person(staffId), changes);
  }

  // Here "404, nobody has that id" is good news, not an error
  isStaffIdFree(staffId: string): Observable<boolean> {
    return this.employee(staffId).pipe(
      map(() => false),
      catchError((error: unknown) =>
        error instanceof HttpErrorResponse && error.status === 404
          ? of(true)
          : throwError(() => error),
      ),
    );
  }

  nextRun(): Observable<NextRun> {
    return this.http.get<NextRun>(`${this.url}/runs/next`);
  }

  payMonth(run: NewRun): Observable<RunDetails> {
    return this.http.post<RunDetails>(`${this.url}/runs`, run);
  }

  // Our addresses take sf001 too; the API wants SF001
  private person(staffId: string): string {
    return `${this.url}/employees/${encodeURIComponent(staffId.toUpperCase())}`;
  }
}
