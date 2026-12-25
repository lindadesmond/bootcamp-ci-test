import { Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { PayrollApi } from '../data/payroll-api';
import { PayslipTable } from '../shared/payslip-table';
import { ProblemMessage } from '../shared/problem-message';

//   /my-payslips   for an employee: their own, and nobody else's
@Component({
  selector: 'app-my-payslips-page',
  imports: [PayslipTable, ProblemMessage],
  template: `
    <h1>My payslips</h1>
    @if (payslips.error(); as error) {
      <app-problem-message [error]="error" />
    } @else if (payslips.value(); as list) {
      <app-payslip-table [payslips]="list" />
    } @else {
      <p id="loading">Loading…</p>
    }
  `,
})
export class MyPayslipsPage {
  private readonly api = inject(PayrollApi);
  protected readonly payslips = rxResource({
    stream: () => this.api.myPayslips(),
  });
}
