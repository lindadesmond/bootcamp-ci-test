import { Pay } from './models';

const NAIRA = new Intl.NumberFormat('en-NG', {
  style: 'currency',
  currency: 'NGN',
});

const MONTH = new Intl.DateTimeFormat('en-GB', {
  month: 'long',
  year: 'numeric',
  timeZone: 'UTC',
});

// 420000 -> ₦420,000.00
export function naira(amount: number): string {
  return NAIRA.format(amount);
}

// '2027-03' -> March 2027
export function monthName(month: string): string {
  return MONTH.format(new Date(`${month}-01T00:00:00Z`));
}

// ₦420,000.00 a month | ₦3,000.00 a day | not known
export function payText(pay: Pay | null): string {
  if (pay === null) {
    return 'not known';
  }
  switch (pay.basis) {
    case 'monthly':
      return `${naira(pay.amount)} a month`;
    case 'daily':
      return `${naira(pay.amount)} a day`;
  }
}
