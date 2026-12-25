import { ValidationErrors } from '@angular/forms';
import { naira } from '../data/format';

// The sentence for each rule, in ONE place: every form says the same thing
// in the same words. The first rule that is broken is enough.
const MESSAGES: Record<string, (detail: never) => string> = {
  required: () => 'Fill this in',
  confirmed: () => 'Please confirm',
  notBlank: () => 'Spaces are not enough',
  minlength: (d: { requiredLength: number }) =>
    `At least ${d.requiredLength} characters`,
  maxlength: (d: { requiredLength: number }) =>
    `No more than ${d.requiredLength} characters`,
  min: (d: { min: number }) => `Not less than ${d.min}`,
  max: (d: { max: number }) => `Not more than ${d.max}`,
  staffIdFormat: () => 'Two capital letters and three digits, like SF015',
  staffIdTaken: (id: string) => `${id} is already somebody's staff id`,
  wholeNumber: () => 'Whole days only',
  minimumWage: (d: { least: number; total: number }) =>
    `${naira(d.total)} a month is less than the minimum wage, ` +
    `${naira(d.least)}`,
  server: (text: string) => text, // what the API said (server-errors.ts)
};

export function messageFor(errors: ValidationErrors | null): string | null {
  const [rule, detail] = Object.entries(errors ?? {})[0] ?? [];
  if (rule === undefined) {
    return null;
  }
  return MESSAGES[rule]?.(detail as never) ?? 'This is not right';
}
