// Week 4's Result<T>, in TypeScript: a union instead of a class. The caller
// must look at `ok` before `value` or `error` exists.
export type Result<T> =
  | { ok: true; value: T }
  | { ok: false; error: string };

// A pay month from an address: '2027-03', from January 2026 on
export function parseMonth(text: string): Result<string> {
  const match = /^(\d{4})-(\d{2})$/.exec(text);
  if (match === null) {
    return { ok: false, error: `'${text}' is not a month like 2027-03` };
  }
  const [, year, month] = match;
  if (Number(month) < 1 || Number(month) > 12) {
    return { ok: false, error: `There is no month ${month}` };
  }
  if (Number(year) < 2026) {
    return { ok: false, error: 'The first pay month is 2026-01' };
  }
  return { ok: true, value: text };
}
