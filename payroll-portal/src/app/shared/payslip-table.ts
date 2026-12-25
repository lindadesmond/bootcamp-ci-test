import { Component, computed, input } from '@angular/core';
import { monthName } from '../data/format';
import { Payslip } from '../data/models';
import { NairaPipe } from './naira-pipe';

// <app-payslip-table [payslips]="..." />: for Payroll's page about one
// person, and for that person's own page
@Component({
  selector: 'app-payslip-table',
  imports: [NairaPipe],
  template: `
    @if (payslips().length > 0) {
      <table id="payslips">
        <thead>
          <tr>
            <th>Month</th>
            <th class="n">Days</th>
            <th class="n">Gross</th>
            <th class="n">PAYE</th>
            <th class="n">Net</th>
          </tr>
        </thead>
        <tbody>
          @for (p of payslips(); track p.month) {
            <tr>
              <td>{{ monthName(p.month) }}</td>
              <td class="n">{{ p.days }}</td>
              <td class="n">{{ p.gross | naira }}</td>
              <td class="n">{{ p.paye | naira }}</td>
              <td class="n">{{ p.net | naira }}</td>
            </tr>
          }
        </tbody>
        <tfoot>
          <tr>
            <th colspan="4">Total net</th>
            <td class="n" id="total-net">{{ totalNet() | naira }}</td>
          </tr>
        </tfoot>
      </table>
    } @else {
      <p>No payslips yet.</p>
    }
  `,
})
export class PayslipTable {
  readonly payslips = input.required<readonly Payslip[]>();
  protected readonly totalNet = computed(() =>
    this.payslips().reduce((sum, p) => sum + p.net, 0),
  );
  protected readonly monthName = monthName;
}
