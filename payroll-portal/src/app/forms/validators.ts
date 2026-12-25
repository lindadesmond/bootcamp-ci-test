import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

// Our own rules (Week 13). A validator is a function: it gets a control and
// gives null (nothing wrong), or an object that says what is wrong. The KEY
// is the rule's name; the value is whatever the message needs.
//
// An EMPTY box is not their business: Validators.required says that.

// Validators.required is happy with '   '
export const notBlank: ValidatorFn = (control) =>
  typeof control.value === 'string' && control.value !== '' &&
  control.value.trim() === ''
    ? { notBlank: true }
    : null;

// SF015: two capital letters, three digits - as the API wants it
export const staffIdFormat: ValidatorFn = (control) =>
  control.value === '' || /^[A-Z]{2}\d{3}$/.test(control.value as string)
    ? null
    : { staffIdFormat: true };

// <input type="number"> takes 2.5 too, and gives null when it is empty
export const wholeNumber: ValidatorFn = (control) =>
  control.value === null || Number.isInteger(control.value)
    ? null
    : { wholeNumber: true };

// A box that must be ticked. Validators.requiredTrue checks the same, but
// calls its error 'required' - and "Fill this in" is no help for a tick.
export const confirmed: ValidatorFn = (control) =>
  control.value === true ? null : { confirmed: true };

// A rule with a number in it: a function that MAKES a validator. And a rule
// about four boxes together, so it belongs to their GROUP.
export function minimumWage(least: number): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const { basic, housing, transport, other } =
      group.value as Record<string, number | null>;
    if (!basic) {
      return null; // not filled in yet: "required" says so
    }
    const total = basic + (housing ?? 0) + (transport ?? 0) + (other ?? 0);
    return total < least ? { minimumWage: { least, total } } : null;
  };
}
