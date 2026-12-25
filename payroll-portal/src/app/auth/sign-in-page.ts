import { Component, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { finalize } from 'rxjs';
import { ProblemMessage } from '../shared/problem-message';
import { Session } from './session';

//   /sign-in?returnUrl=/runs
@Component({
  selector: 'app-sign-in-page',
  imports: [ProblemMessage],
  template: `
    <h1>Sign in</h1>
    <form (submit)="signIn($event, name.value, pass.value)">
      <label>User name
        <input #name id="user-name" autocomplete="username" required />
      </label>
      <label>Password
        <input #pass id="password" type="password"
               autocomplete="current-password" required />
      </label>
      <button type="submit" [disabled]="busy()">Sign in</button>
    </form>
    @if (error(); as e) {
      <app-problem-message [error]="e" />
    }
  `,
  styles: `
    form { display: grid; gap: 1rem; max-width: 20rem; }
    label { display: grid; gap: 0.2rem; }
    input, button { font: inherit; padding: 0.4rem; }
  `,
})
export class SignInPage {
  private readonly session = inject(Session);
  private readonly router = inject(Router);

  // ?returnUrl=... fills this, like :staffId fills the employee page
  readonly returnUrl = input<string>();

  protected readonly busy = signal(false);
  protected readonly error = signal<unknown>(null);

  protected signIn(event: Event, userName: string, password: string): void {
    event.preventDefault(); // or the browser loads the page again
    this.busy.set(true);
    this.error.set(null);
    this.session
      .signIn(userName, password)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        // navigateByUrl stays inside the portal: no other site can be meant
        next: () => void this.router.navigateByUrl(this.returnUrl() ?? '/'),
        error: (e: unknown) => this.error.set(e),
      });
  }
}
