import { Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { monthName } from '../data/format';
import { PayrollApi } from '../data/payroll-api';
import { NairaPipe } from '../shared/naira-pipe';
import { ProblemMessage } from '../shared/problem-message';

//   /runs/2027-03   one month, department by department
@Component({
  selector: 'app-run-page',
  imports: [NairaPipe, ProblemMessage, RouterLink],
  template: `
    <h1>{{ monthName(month()) }}</h1>
    @if (run.error(); as error) {
      <app-problem-message [error]="error" />
    } @else if (run.value(); as r) {
      <p>{{ r.totals.people }} people paid,
        net <strong id="net">{{ r.totals.net | naira }}</strong>.</p>
      <table>
        <thead>
          <tr>
            <th>Department</th>
            <th class="n">People</th>
            <th class="n">Gross</th>
            <th class="n">Employer cost</th>
          </tr>
        </thead>
        <tbody>
          @for (d of r.departments; track d.department) {
            <tr>
              <td>{{ d.department }}</td>
              <td class="n">{{ d.people }}</td>
              <td class="n">{{ d.gross | naira }}</td>
              <td class="n">{{ d.employerCost | naira }}</td>
            </tr>
          }
        </tbody>
      </table>
    } @else {
      <p id="loading">Loading…</p>
    }
    <p><a routerLink="/runs">All pay runs</a></p>
  `,
})
export class RunPage {
  private readonly api = inject(PayrollApi);

  readonly month = input.required<string>();
  protected readonly run = rxResource({
    params: () => this.month(),
    stream: ({ params: month }) => this.api.run(month),
  });
  protected readonly monthName = monthName;
}
