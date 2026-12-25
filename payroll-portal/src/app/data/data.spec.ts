import { monthName, naira, payText } from './format';
import { isStatus } from './models';
import { parseMonth } from './parse';

// From Week 11: TypeScript only. No browser, no Angular.

describe('models: a type guard', () => {
  it('knows the four statuses', () => {
    expect(['Active', 'OnLeave', 'Suspended', 'Exited'].every(isStatus))
      .toBe(true);
  });

  it('refuses anything else, also another case', () => {
    expect(['', 'active', 'Fired'].some(isStatus)).toBe(false);
  });
});

describe('format', () => {
  it('writes naira with kobo', () => {
    expect(naira(420000)).toBe('₦420,000.00');
    expect(naira(9136895.08)).toBe('₦9,136,895.08');
  });

  it('writes a month in words', () => {
    expect(monthName('2027-03')).toBe('March 2027');
    expect(monthName('2026-12')).toBe('December 2026');
  });

  it('writes monthly pay, daily pay and unknown pay', () => {
    const effectiveFrom = '2027-01-01';
    expect(payText({
      basis: 'monthly', amount: 420000, effectiveFrom, joinsNhf: true,
    })).toBe('₦420,000.00 a month');
    expect(payText({
      basis: 'daily', amount: 3000, effectiveFrom, joinsNhf: null,
    })).toBe('₦3,000.00 a day');
    expect(payText(null)).toBe('not known');
  });
});

describe('parseMonth: a Result', () => {
  it('gives the month back when it is one', () => {
    expect(parseMonth('2027-03')).toEqual({ ok: true, value: '2027-03' });
  });

  it('refuses text that is not a month', () => {
    expect(parseMonth('march')).toEqual({
      ok: false, error: "'march' is not a month like 2027-03",
    });
    expect(parseMonth('2027-3').ok).toBe(false);
  });

  it('refuses month 13, month 0 and a month before 2026', () => {
    expect(parseMonth('2027-13')).toEqual({
      ok: false, error: 'There is no month 13',
    });
    expect(parseMonth('2027-00').ok).toBe(false);
    expect(parseMonth('2025-12')).toEqual({
      ok: false, error: 'The first pay month is 2026-01',
    });
  });
});
