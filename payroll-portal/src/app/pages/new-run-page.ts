import { Component, effect, inject, signal } from '@angular/core';
import {
  rxResource,
  takeUntilDestroyed,
  toSignal,
} from '@angular/core/rxjs-interop';
import {
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  catchError,
  EMPTY,
  exhaustMap,
  finalize,
  map,
  Subject,
} from 'rxjs';
import { monthName } from '../data/format';
import { CasualWorker, NewRun } from '../data/models';
import { PayrollApi } from '../data/payroll-api';
import { PayrollStore } from '../data/payroll-store';
import { FieldError } from '../forms/field-error';
import { confirmed, wholeNumber } from '../forms/validators';
import { ProblemMessage } from '../shared/problem-message';

// One row: whose timesheet, and how many days
type Timesheet = FormGroup<{
  staffId: FormControl<string>;
  daysWorked: FormControl<number | null>;
}>;

//   /runs/new   pay the next month (Payroll)
@Component({
  selector: 'app-new-run-page',
  imports: [FieldError, ProblemMessage, ReactiveFormsModule, RouterLink],
  templateUrl: './new-run-page.html',
})
export class NewRunPage {
  private readonly api = inject(PayrollApi);
  private readonly store = inject(PayrollStore);
  private readonly router = inject(Router);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly monthName = monthName;

  // Always a fresh question: which month is next, and who works by the day
  protected readonly next = rxResource({ stream: () => this.api.nextRun() });

  protected readonly form = this.fb.group({
    timesheets: this.fb.array<Timesheet>([]),
    checked: [false, confirmed],
  });
  protected readonly timesheets = this.form.controls.timesheets;

  // The days together, while they are typed: valueChanges as a signal
  protected readonly totalDays = toSignal(
    this.timesheets.valueChanges.pipe(
      map((rows) => rows.reduce((sum, r) => sum + (r.daysWorked ?? 0), 0)),
    ),
    { initialValue: 0 },
  );

  protected readonly busy = signal(false);
  protected readonly error = signal<unknown>(null);
  private readonly orders = new Subject<NewRun>();

  constructor() {
    // Nobody knows how many rows until the API has answered
    effect(() => {
      if (this.next.hasValue()) {
        const { casuals, days } = this.next.value();
        this.timesheets.clear();
        for (const worker of casuals) {
          this.timesheets.push(this.row(worker, days));
        }
      }
    });

    // exhaustMap: while one payment is on its way, more clicks are IGNORED.
    // (switchMap would give up the first and send a second.)
    this.orders
      .pipe(
        exhaustMap((run) => {
          this.busy.set(true);
          this.error.set(null);
          return this.store.payMonth(run).pipe(
            // Caught INSIDE: an error that reaches `orders` would end it,
            // and the button would never work again
            catchError((e: unknown) => {
              this.error.set(e);
              return EMPTY;
            }),
            finalize(() => this.busy.set(false)),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((paid) =>
        void this.router.navigate(['/runs', paid.totals.month]));
  }

  protected pay(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid || !this.next.hasValue()) {
      return;
    }
    this.orders.next({
      month: this.next.value().month,
      timesheets: this.timesheets.getRawValue().map((r) => ({
        staffId: r.staffId,
        daysWorked: r.daysWorked ?? 0, // required: never null here
      })),
    });
  }

  private row(worker: CasualWorker, days: number): Timesheet {
    return this.fb.group({
      staffId: worker.staffId,
      daysWorked: new FormControl<number | null>(null, [
        Validators.required, wholeNumber,
        Validators.min(0), Validators.max(days)]),
    });
  }
}
