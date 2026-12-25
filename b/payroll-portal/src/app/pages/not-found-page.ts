import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

// Any address that no other route took
@Component({
  selector: 'app-not-found-page',
  imports: [RouterLink],
  template: `
    <h1>There is no page here</h1>
    <p>Check the address, or go to
      <a routerLink="/employees">the employees</a>.</p>
  `,
})
export class NotFoundPage {}
