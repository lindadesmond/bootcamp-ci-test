import { computed, inject, Injectable, linkedSignal } from '@angular/core';
import { Observable, of, tap } from 'rxjs';
import { Session } from '../auth/session';
import { monthName } from './format';
import {
  Employee,
  EmployeeChanges,
  MonthTotals,
  NewEmployee,
  NewRun,
  RunDetails,
} from './models';
import { PayrollApi } from './payroll-api';

// What several pages share. null: not asked yet.
interface State {
  runs: readonly MonthTotals[] | null;
  departments: readonly string[] | null;
  notice: string | null; // "Saved ...", for the page that comes next
}

const EMPTY: State = { runs: null, departments: null, notice: null };

// A STORE (Week 13): one object that keeps shared data, with one way in.
//   Pages READ signals: store.runs(), store.latest(), store.notice()
//   Pages CALL methods: store.payMonth(run). Only they change the state.
// So when a number is wrong, there is one file to look in.
@Injectable({ providedIn: 'root' })
export class PayrollStore {
  private readonly api = inject(PayrollApi);
  private readonly user = inject(Session).user;

  // Another person signs in, or nobody: a new, EMPTY state, by itself. The
  // next user of this browser must never see the last one's figures.
  private readonly state = linkedSignal({
    source: this.user,
    computation: () => EMPTY,
  });

  readonly runs = computed(() => this.state().runs);
  readonly departments = computed(() => this.state().departments);
  readonly notice = computed(() => this.state().notice);
  readonly latest = computed(() => this.runs()?.at(-1) ?? null);

  // ---- reading: the API is asked once, then the answer is kept ----

  loadRuns(): Observable<readonly MonthTotals[]> {
    const known = this.runs();
    return known ? of(known) : this.keep(this.api.runs(),
      (runs) => ({ runs }));
  }

  loadDepartments(): Observable<readonly string[]> {
    const known = this.departments();
    return known ? of(known) : this.keep(this.api.departments(),
      (departments) => ({ departments }));
  }

  // ---- changing: first the API; only its "yes" changes the state ----

  payMonth(run: NewRun): Observable<RunDetails> {
    return this.keep(this.api.payMonth(run), (paid) => {
      const runs = this.runs();
      return {
        // A NEW array: a signal compares, and the old one changed inside
        // would look the same to it. Not loaded yet: the page will ask.
        runs: runs && [...runs, paid.totals],
        notice: `${monthName(run.month)} is paid`,
      };
    });
  }

  addEmployee(person: NewEmployee): Observable<Employee> {
    return this.keep(this.api.addEmployee(person), (added) => ({
      notice: `Added ${added.staffId} ${added.name}`,
    }));
  }

  updateEmployee(staffId: string, changes: EmployeeChanges): Observable<void> {
    return this.keep(this.api.updateEmployee(staffId, changes), () => ({
      notice: `Saved the changes to ${staffId}`,
    }));
  }

  dismiss(): void {
    this.patch({ notice: null });
  }

  // When the answer comes, its news goes into the state - unless somebody
  // else has signed in while we waited
  private keep<T>(
    question: Observable<T>, news: (answer: T) => Partial<State>,
  ): Observable<T> {
    const asker = this.user();
    return question.pipe(
      tap((answer) => {
        if (this.user() === asker) {
          this.patch(news(answer));
        }
      }),
    );
  }

  private patch(news: Partial<State>): void {
    this.state.update((state) => ({ ...state, ...news }));
  }
}
