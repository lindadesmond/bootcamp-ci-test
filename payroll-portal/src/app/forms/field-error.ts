import { Component, computed, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl } from '@angular/forms';
import { map, startWith, switchMap } from 'rxjs';
import { messageFor } from './messages';

// <app-field-error id="name-error" [control]="form.controls.name" />
// What is wrong with one box - but only once the person has been there.
@Component({
  selector: 'app-field-error',
  template: `
    @if (text(); as t) {
      <span class="error">{{ t }}</span>
    }
  `,
  styles: `.error { color: #b3261e; font-size: 0.9rem; }`,
})
export class FieldError {
  readonly control = input.required<AbstractControl>();

  // A control is not a signal: its events (a new value, a new status, "the
  // person left the box") come as an Observable. switchMap: another control,
  // another stream. startWith: look once before anything has happened.
  private readonly seen = toSignal(
    toObservable(this.control).pipe(
      switchMap((control) =>
        control.events.pipe(
          startWith(null),
          map(() => (control.touched ? control.errors : null)),
        ),
      ),
    ),
    { initialValue: null },
  );

  protected readonly text = computed(() => messageFor(this.seen()));
}
