import { Component, effect, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import {
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { PayrollApi } from '../data/payroll-api';
import { PayrollStore } from '../data/payroll-store';
import { FieldError } from '../forms/field-error';
import { showInForm } from '../forms/server-errors';
import { notBlank } from '../forms/validators';
import { ProblemMessage } from '../shared/problem-message';

//   /employees/SF001/edit   correct somebody's details (HR)
@Component({
  selector: 'app-edit-employee-page',
  imports: [FieldError, ProblemMessage, ReactiveFormsModule, RouterLink],
  templateUrl: './edit-employee-page.html',
})
export class EditEmployeePage {
  private readonly api = inject(PayrollApi);
  private readonly store = inject(PayrollStore);
  private readonly router = inject(Router);

  readonly staffId = input.required<string>();

  protected readonly employee = rxResource({
    params: () => this.staffId(),
    stream: ({ params: staffId }) => this.api.employee(staffId),
  });
  protected readonly departments = rxResource({
    stream: () => this.store.loadDepartments(),
    defaultValue: [],
  });

  // The form is an OBJECT, here in the class: names, first values, rules.
  // The template only says which box shows which control. "NonNullable": a
  // control that is reset goes back to its first value, not to null, so
  // form.controls.name.value is a string and TypeScript knows it.
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, notBlank,
      Validators.minLength(2), Validators.maxLength(100)]],
    department: ['', Validators.required],
    annualRent: [0, [Validators.required, Validators.min(0),
      Validators.max(100_000_000)]],
  });

  protected readonly busy = signal(false);
  protected readonly error = signal<unknown>(null);

  constructor() {
    // When the person has arrived from the API, their details go into the
    // boxes. reset: a new beginning - nothing touched, nothing changed.
    effect(() => {
      if (this.employee.hasValue()) {
        const { name, department, annualRent } = this.employee.value();
        this.form.reset({ name, department, annualRent });
      }
    });
  }

  protected save(): void {
    this.form.markAllAsTouched(); // now every box shows what is wrong
    if (this.form.invalid || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    const changes = this.form.getRawValue();
    this.store
      .updateEmployee(this.staffId().toUpperCase(),
        { ...changes, name: changes.name.trim() })
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: () =>
          void this.router.navigate(['/employees', this.staffId()]),
        error: (e: unknown) =>
          this.error.set(showInForm(this.form, e) ? null : e),
      });
  }
}
