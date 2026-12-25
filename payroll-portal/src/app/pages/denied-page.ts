import { Component, inject } from '@angular/core';
import { Session } from '../auth/session';

//   /not-allowed   signed in, but this page is for another role
@Component({
  selector: 'app-denied-page',
  template: `
    <h1>Not for your role</h1>
    <p>You are signed in as <strong>{{ user()?.userName }}</strong>. If you
      need this page for your work, ask the administrator.</p>
  `,
})
export class DeniedPage {
  protected readonly user = inject(Session).user;
}
