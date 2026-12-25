import { Component, computed, input } from '@angular/core';
import { explain, referenceOf } from '../data/problem';

// <app-problem-message [error]="list.error()" />
@Component({
  selector: 'app-problem-message',
  template: `
    <p role="alert">{{ text() }}
      @if (reference(); as id) {
        <small>Reference for the IT desk: <code>{{ id }}</code></small>
      }
    </p>
  `,
  styles: `
    p { border-left: 4px solid #b3261e; padding: 0.5rem 1rem;
        background: #fdecea; }
    small { display: block; }
  `,
})
export class ProblemMessage {
  readonly error = input.required<unknown>();
  protected readonly text = computed(() => explain(this.error()));
  protected readonly reference = computed(() => referenceOf(this.error()));
}
