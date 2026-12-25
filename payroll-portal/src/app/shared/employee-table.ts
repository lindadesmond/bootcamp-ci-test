import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { EmployeeListItem } from '../data/models';
import { StatusBadge } from './status-badge';

// A list of people as a table. It does not know where they come from.
@Component({
  selector: 'app-employee-table',
  imports: [RouterLink, StatusBadge],
  templateUrl: './employee-table.html',
})
export class EmployeeTable {
  readonly employees = input.required<readonly EmployeeListItem[]>();
}
