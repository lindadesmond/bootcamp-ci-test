import { Component, inject, signal } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  FormControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { filter, finalize, startWith, switchMap, take } from 'rxjs';
import { Kind, NewEmployee } from '../data/models';
import { PayrollApi } from '../data/payroll-api';
import { PayrollStore } from '../data/payroll-store';
import { FieldError } from '../forms/field-error';
import { showInForm } from '../forms/server-errors';
import { staffIdFree } from '../forms/staff-id-free';
import { minimumWage, notBlank, staffIdFormat } from '../forms/validators';
import { ProblemMessage } from '../shared/problem-message';

// The same limits as the API's: they are here for a quick answer, and there
// because a request need not come from this form
const MAX = 100_000_000;
const amount = (least: number, most = MAX) =>
  [Validators.required, Validators.min(least), Validators.max(most)];

// A money box that starts EMPTY: null until somebody types a number
const money = (least: number, most = MAX) =>
  new FormControl<number | null>(null, amount(least, most));

//   /employees/new   somebody joins (HR)
@Component({
  selector: 'app-new-employee-page',
  imports: [FieldError, ProblemMessage, ReactiveFormsModule, RouterLink],
  templateUrl: './new-employee-page.html',
})
export class NewEmployeePage {
  private readonly store = inject(PayrollStore);
  private readonly router = inject(Router);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly departments = rxResource({
    stream: () => this.store.loadDepartments(),
    defaultValue: [],
  });

  protected readonly form = this.fb.group({
    staffId: ['', {
      validators: [Validators.required, staffIdFormat],
      asyncValidators: staffIdFree(inject(PayrollApi)),
    }],
    name: ['', [Validators.required, notBlank,
      Validators.minLength(2), Validators.maxLength(100)]],
    department: ['', Validators.required],
    hireDate: ['', Validators.required],
    annualRent: [0, amount(0)],
    kind: this.fb.control<Kind>('Salaried'),
    // A group in the group, with a rule of its own
    salary: this.fb.group({
      basic: money(1),
      housing: [0, amount(0)],
      transport: [0, amount(0)],
      other: [0, amount(0)],
      joinsNhf: false,
    }, { validators: minimumWage(70_000) }),
    dailyRate: money(1, 1_000_000),
  });

  protected readonly busy = signal(false);
  protected readonly error = signal<unknown>(null);

  constructor() {
    // Salary OR daily rate. A DISABLED control is not checked, and is not
    // in form.value: the other half of the form does not exist.
    const { kind, salary, dailyRate } = this.form.controls;
    kind.valueChanges
      .pipe(startWith(kind.value), takeUntilDestroyed())
      .subscribe((value) => {
        const salaried = value === 'Salaried';
        salary[salaried ? 'enable' : 'disable']();
        dailyRate[salaried ? 'disable' : 'enable']();
      });
  }

  protected save(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    // PENDING: the staff id is still being asked. Wait for VALID or
    // INVALID, once; only then send.
    this.form.statusChanges
      .pipe(
        startWith(this.form.status),
        filter((status) => status !== 'PENDING'),
        take(1),
        filter((status) => status === 'VALID'),
        switchMap(() => this.store.addEmployee(this.person())),
        finalize(() => this.busy.set(false)),
      )
      .subscribe({
        next: (added) =>
          void this.router.navigate(['/employees', added.staffId]),
        error: (e: unknown) =>
          this.error.set(showInForm(this.form, e) ? null : e),
      });
  }

  // The form's value -> what the API takes. Without the disabled half: the
  // API refuses a salary AND a daily rate.
  private person(): NewEmployee {
    const { salary, dailyRate, ...rest } = this.form.getRawValue();
    const person = { ...rest, name: rest.name.trim() };
    return rest.kind === 'Salaried'
      ? { ...person, salary: { ...salary, basic: salary.basic! } }
      : { ...person, dailyRate: dailyRate! };
  }
}
