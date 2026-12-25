import { Component, inject, linkedSignal, signal } from '@angular/core';
import {
  rxResource,
  toObservable,
  toSignal,
} from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';
import { Session } from '../auth/session';
import { EmployeeListItem, PagedResponse } from '../data/models';
import { PayrollApi } from '../data/payroll-api';
import { PayrollStore } from '../data/payroll-store';
import { EmployeeTable } from '../shared/employee-table';
import { Pager } from '../shared/pager';
import { ProblemMessage } from '../shared/problem-message';

//   /employees   the staff list, searched and cut into pages by the API
@Component({
  selector: 'app-employees-page',
  imports: [EmployeeTable, Pager, ProblemMessage, RouterLink],
  templateUrl: './employees-page.html',
})
export class EmployeesPage {
  private readonly api = inject(PayrollApi);
  private readonly store = inject(PayrollStore);
  protected readonly can = inject(Session).can;

  // What the user types, and what we ask for: 300 ms after the last key
  protected readonly text = signal('');
  private readonly search = toSignal(
    toObservable(this.text).pipe(
      debounceTime(300),
      map((text) => text.trim()),
      distinctUntilChanged(),
    ),
    { initialValue: '' },
  );
  protected readonly department = signal('');

  // The page number goes back to 1 by itself when the question changes
  protected readonly page = linkedSignal({
    source: () => [this.search(), this.department()],
    computation: () => 1,
  });

  // A resource: when params changes it asks again, and drops the answer to
  // the older question (switchMap, built in)
  protected readonly list = rxResource({
    params: () => ({
      search: this.search(),
      department: this.department(),
      page: this.page(),
    }),
    stream: ({ params }) => this.api.employees(params),
  });

  // While the next page is on its way, the last one stays on the screen
  protected readonly shown = linkedSignal<
    PagedResponse<EmployeeListItem> | undefined,
    PagedResponse<EmployeeListItem> | undefined
  >({
    source: () => (this.list.hasValue() ? this.list.value() : undefined),
    computation: (now, before) => now ?? before?.value,
  });

  // From the store (Week 13): three pages need them, the API is asked once
  protected readonly departments = rxResource({
    stream: () => this.store.loadDepartments(),
    defaultValue: [],
  });
}
