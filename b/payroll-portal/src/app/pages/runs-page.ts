import { Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { monthName } from '../data/format';
import { PayrollStore } from '../data/payroll-store';
import { NairaPipe } from '../shared/naira-pipe';
import { ProblemMessage } from '../shared/problem-message';

//   /runs   the paid months
@Component({
  selector: 'app-runs-page',
  imports: [NairaPipe, ProblemMessage, RouterLink],
  template: `
    <h1>Pay runs</h1>
    <p><a class="button" routerLink="/runs/new">Pay the next month</a></p>
    @if (loading.error(); as error) {
      <app-problem-message [error]="error" />
    } @else if (store.runs(); as list) {
      <table>
        <thead>
          <tr>
            <th>Month</th>
            <th class="n">People</th>
            <th class="n">Gross</th>
            <th class="n">Net to banks</th>
          </tr>
        </thead>
        <tbody>
          @for (run of list; track run.month) {
            <tr>
              <td>
                <a [routerLink]="['/runs', run.month]">
                  {{ monthName(run.month) }}
                </a>
              </td>
              <td class="n">{{ run.people }}</td>
              <td class="n">{{ run.gross | naira }}</td>
              <td class="n">{{ run.net | naira }}</td>
            </tr>
          } @empty {
            <tr><td colspan="4">No month has been paid yet.</td></tr>
          }
        </tbody>
      </table>
    } @else {
      <p id="loading">Loading…</p>
    }
  `,
})
export class RunsPage {
  // The figures are the store's: a month that was just paid is in them
  protected readonly store = inject(PayrollStore);
  protected readonly loading = rxResource({
    stream: () => this.store.loadRuns(),
  });
  protected readonly monthName = monthName;
}
