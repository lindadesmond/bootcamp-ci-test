import { Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Session } from '../auth/session';
import { payText } from '../data/format';
import { PayrollApi } from '../data/payroll-api';
import { PayslipTable } from '../shared/payslip-table';
import { ProblemMessage } from '../shared/problem-message';
import { StatusBadge } from '../shared/status-badge';

//   /employees/SF001   one person and, for Payroll, their payslips
@Component({
  selector: 'app-employee-page',
  imports: [PayslipTable, ProblemMessage, RouterLink, StatusBadge],
  templateUrl: './employee-page.html',
})
export class EmployeePage {
  private readonly api = inject(PayrollApi);
  protected readonly can = inject(Session).can;

  // The router fills this from the address: :staffId
  readonly staffId = input.required<string>();

  // Another staff id: params changes, and the resource asks again
  protected readonly employee = rxResource({
    params: () => this.staffId(),
    stream: ({ params: staffId }) => this.api.employee(staffId),
  });

  // params gives undefined: no question at all. HR would only get 403.
  protected readonly payslips = rxResource({
    params: () => (this.can().readPay ? this.staffId() : undefined),
    stream: ({ params: staffId }) => this.api.payslips(staffId),
  });

  protected readonly payText = payText;
}
