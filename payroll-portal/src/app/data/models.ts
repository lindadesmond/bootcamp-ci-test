// The JSON of Week 10's API as TypeScript types: the same property names,
// the same shapes. Types exist only while you write: the browser gets none.

// A list of values AND a type made from it: 'Active' | 'OnLeave' | ...
export const STATUSES = ['Active', 'OnLeave', 'Suspended', 'Exited'] as const;
export type Status = (typeof STATUSES)[number];

export type Kind = 'Salaried' | 'Daily';

// A discriminated union: `basis` says which of the two shapes this is, and
// after `if (pay.basis === 'monthly')` TypeScript knows it too
export interface MonthlyPay {
  basis: 'monthly';
  amount: number;
  effectiveFrom: string;
  joinsNhf: boolean;
}

export interface DailyPay {
  basis: 'daily';
  amount: number;
  effectiveFrom: string;
  joinsNhf: null;
}

export type Pay = MonthlyPay | DailyPay;

// GET /api/employees: one line of the list. No pay in it: the API sends a
// list only what a list needs.
export interface EmployeeListItem {
  staffId: string;
  name: string;
  department: string;
  kind: Kind;
  status: Status;
  hireDate: string;
}

// GET /api/employees/SF001
export interface Employee {
  staffId: string;
  name: string;
  department: string;
  kind: Kind;
  status: Status;
  hireDate: string; // JSON has no dates: '2023-03-01'
  exitDate: string | null;
  annualRent: number;
  pay: Pay | null;
}

// GET /api/employees/SF001/payslips
export interface Payslip {
  month: string;
  days: number;
  gross: number;
  pension: number;
  nhf: number;
  paye: number;
  net: number;
}

// GET /api/runs
export interface MonthTotals {
  month: string;
  people: number;
  gross: number;
  paye: number;
  pension: number;
  nhf: number;
  net: number;
  employerCost: number;
}

export interface DepartmentCost {
  department: string;
  people: number;
  gross: number;
  paye: number;
  employerCost: number;
}

// GET /api/runs/2027-03
export interface RunDetails {
  totals: MonthTotals;
  departments: DepartmentCost[];
}

// What we SEND (Week 13). POST /api/employees: salary OR dailyRate
export interface NewEmployee {
  staffId: string;
  name: string;
  department: string;
  kind: Kind;
  hireDate: string;
  annualRent: number;
  salary?: Salary;
  dailyRate?: number;
}

export interface Salary {
  basic: number;
  housing: number;
  transport: number;
  other: number;
  joinsNhf: boolean;
}

// PUT /api/employees/SF001: all three, changed or not
export interface EmployeeChanges {
  name: string;
  department: string;
  annualRent: number;
}

// GET /api/runs/next: the month to pay, and who needs a timesheet
export interface NextRun {
  month: string;
  days: number;
  casuals: readonly CasualWorker[];
}

export interface CasualWorker {
  staffId: string;
  name: string;
  department: string;
}

// POST /api/runs
export interface NewRun {
  month: string;
  timesheets: { staffId: string; daysWorked: number }[];
}

// One page of any list, cut by the API: PagedResponse<EmployeeListItem>
export interface PagedResponse<T> {
  items: readonly T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

// POST /api/auth/sign-in and /api/auth/refresh
export interface TokenResponse {
  accessToken: string; // for the Authorization header, 15 minutes
  tokenType: string;
  expiresIn: number;
  refreshToken: string; // buys ONE new pair, within 7 days
  refreshExpires: string;
}

export type Role = 'HR' | 'Payroll' | 'Employee';

// GET /api/auth/me
export interface User {
  userName: string;
  roles: readonly Role[];
  staffId: string | null; // only an Employee has one
}

// A type guard: a check while the program runs that also tells TypeScript
// what it found. Text from an address or a <select> is only a string.
export function isStatus(value: string): value is Status {
  return STATUSES.some((status) => status === value);
}
