import { Component, input, output } from '@angular/core';

// <app-pager [page]="2" [totalPages]="3" (pageChange)="page.set($event)" />
// Data comes IN by inputs, news goes OUT by an output: the pager does not
// change the page itself, it asks its parent to.
@Component({
  selector: 'app-pager',
  template: `
    <nav aria-label="Pages">
      <button type="button" [disabled]="page() <= 1"
              (click)="pageChange.emit(page() - 1)">Previous</button>
      <span>Page {{ page() }} of {{ totalPages() }}</span>
      <button type="button" [disabled]="page() >= totalPages()"
              (click)="pageChange.emit(page() + 1)">Next</button>
    </nav>
  `,
  styles: `
    nav { display: flex; gap: 1rem; align-items: center; }
  `,
})
export class Pager {
  readonly page = input.required<number>();
  readonly totalPages = input.required<number>();
  readonly pageChange = output<number>();
}
