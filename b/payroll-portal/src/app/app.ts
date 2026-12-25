import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Session } from './auth/session';
import { PayrollStore } from './data/payroll-store';
import { Connection } from './errors/connection';
import { PortalErrorHandler } from './errors/portal-error-handler';

// The shell: a header and a menu that stay, and a place for the page
@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly session = inject(Session);
  protected readonly store = inject(PayrollStore);
  protected readonly connection = inject(Connection);
  protected readonly errors = inject(PortalErrorHandler);
}
