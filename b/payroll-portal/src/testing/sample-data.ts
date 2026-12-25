// TEST DATA: real answers of Week 10's API, saved (January to March 2027,
// fictional people). Since Week 12 only fake-api.ts uses it, in the tests:
// it is outside src/app, and ng build leaves it out of the portal.
import { Employee, Payslip, RunDetails } from '../app/data/models';

export const EMPLOYEES: readonly Employee[] = [
  { staffId: 'CW002', name: 'Aisha Danjuma', department: 'Warehouse', kind: 'Daily', status: 'Active', hireDate: '2026-06-01', exitDate: null, annualRent: 0, pay: { basis: 'daily', amount: 3000, effectiveFrom: '2026-06-01', joinsNhf: null } },
  { staffId: 'SF001', name: 'Amaka Obi', department: 'Finance', kind: 'Salaried', status: 'Active', hireDate: '2023-03-01', exitDate: null, annualRent: 1800000, pay: { basis: 'monthly', amount: 420000, effectiveFrom: '2023-03-01', joinsNhf: true } },
  { staffId: 'SF007', name: 'Bisi Alade', department: 'Finance', kind: 'Salaried', status: 'Active', hireDate: '2022-02-14', exitDate: null, annualRent: 900000, pay: { basis: 'monthly', amount: 288000, effectiveFrom: '2022-02-14', joinsNhf: false } },
  { staffId: 'CW005', name: 'Blessing Udo', department: 'Warehouse', kind: 'Daily', status: 'Exited', hireDate: '2023-09-04', exitDate: '2027-01-10', annualRent: 0, pay: { basis: 'daily', amount: 7000, effectiveFrom: '2023-09-04', joinsNhf: null } },
  { staffId: 'CW003', name: 'Chinedu Eke', department: 'Warehouse', kind: 'Daily', status: 'Active', hireDate: '2027-01-20', exitDate: null, annualRent: 360000, pay: { basis: 'daily', amount: 6000, effectiveFrom: '2027-01-01', joinsNhf: null } },
  { staffId: 'SF013', name: 'Chioma Eze', department: 'Sales', kind: 'Salaried', status: 'Active', hireDate: '2026-02-28', exitDate: null, annualRent: 0, pay: { basis: 'monthly', amount: 280000, effectiveFrom: '2026-02-28', joinsNhf: true } },
  { staffId: 'SF006', name: 'Emeka Nwosu', department: 'Sales', kind: 'Salaried', status: 'Exited', hireDate: '2021-09-01', exitDate: '2027-01-15', annualRent: 2400000, pay: { basis: 'monthly', amount: 702000, effectiveFrom: '2021-09-01', joinsNhf: false } },
  { staffId: 'CW004', name: 'Garba Idris', department: 'Warehouse', kind: 'Daily', status: 'Exited', hireDate: '2024-02-12', exitDate: '2027-02-28', annualRent: 0, pay: { basis: 'daily', amount: 5500, effectiveFrom: '2024-02-12', joinsNhf: null } },
  { staffId: 'SF011', name: 'Grace Etim', department: 'Finance', kind: 'Salaried', status: 'Active', hireDate: '2023-05-10', exitDate: null, annualRent: 0, pay: { basis: 'monthly', amount: 240000, effectiveFrom: '2023-05-10', joinsNhf: false } },
  { staffId: 'SF005', name: 'Halima Yusuf', department: 'HR', kind: 'Salaried', status: 'Active', hireDate: '2027-01-18', exitDate: null, annualRent: 1200000, pay: { basis: 'monthly', amount: 496000, effectiveFrom: '2027-01-01', joinsNhf: true } },
  { staffId: 'SF014', name: 'Ibrahim Sule', department: 'Sales', kind: 'Salaried', status: 'Active', hireDate: '2027-03-01', exitDate: null, annualRent: 0, pay: { basis: 'monthly', amount: 320000, effectiveFrom: '2027-03-01', joinsNhf: true } },
  { staffId: 'SF008', name: 'Ifeanyi Okafor', department: 'Operations', kind: 'Salaried', status: 'Exited', hireDate: '2020-04-01', exitDate: '2026-12-31', annualRent: 0, pay: { basis: 'monthly', amount: 320000, effectiveFrom: '2020-04-01', joinsNhf: false } },
  { staffId: 'SF010', name: 'Kunle Adebayo', department: 'Sales', kind: 'Salaried', status: 'Active', hireDate: '2024-08-19', exitDate: null, annualRent: 600000, pay: { basis: 'monthly', amount: 176000, effectiveFrom: '2027-03-01', joinsNhf: false } },
  { staffId: 'SF002', name: 'Musa Bello', department: 'Operations', kind: 'Salaried', status: 'Active', hireDate: '2025-06-16', exitDate: null, annualRent: 0, pay: { basis: 'monthly', amount: 70000, effectiveFrom: '2025-06-16', joinsNhf: false } },
  { staffId: 'SF003', name: 'Ngozi Adeyemi', department: 'Sales', kind: 'Salaried', status: 'Exited', hireDate: '2019-01-07', exitDate: '2027-03-19', annualRent: 6000000, pay: { basis: 'monthly', amount: 2800000, effectiveFrom: '2019-01-07', joinsNhf: false } },
  { staffId: 'CW001', name: 'Sunday Okon', department: 'Warehouse', kind: 'Daily', status: 'Active', hireDate: '2025-11-03', exitDate: null, annualRent: 0, pay: { basis: 'daily', amount: 6500, effectiveFrom: '2025-11-03', joinsNhf: null } },
  { staffId: 'CW006', name: 'Tope Ajayi', department: 'Warehouse', kind: 'Daily', status: 'Active', hireDate: '2026-08-17', exitDate: null, annualRent: 0, pay: { basis: 'daily', amount: 6000, effectiveFrom: '2026-08-17', joinsNhf: null } },
  { staffId: 'SF004', name: 'Tunde Bakare', department: 'Operations', kind: 'Salaried', status: 'Active', hireDate: '2016-05-02', exitDate: null, annualRent: 0, pay: { basis: 'monthly', amount: 7000000, effectiveFrom: '2016-05-02', joinsNhf: false } },
  { staffId: 'CW007', name: 'Yakubu Musa', department: 'Warehouse', kind: 'Daily', status: 'Active', hireDate: '2027-02-08', exitDate: null, annualRent: 0, pay: { basis: 'daily', amount: 6000, effectiveFrom: '2027-02-01', joinsNhf: null } },
  { staffId: 'SF009', name: 'Zainab Lawal', department: 'HR', kind: 'Salaried', status: 'Active', hireDate: '2027-02-01', exitDate: null, annualRent: 0, pay: { basis: 'monthly', amount: 416000, effectiveFrom: '2027-01-01', joinsNhf: true } },
];

export const PAYSLIPS: Readonly<Record<string, readonly Payslip[]>> = {
  CW002: [
    { month: '2027-01', days: 20, gross: 60000, pension: 0, nhf: 0, paye: 0, net: 60000 },
    { month: '2027-02', days: 18, gross: 54000, pension: 0, nhf: 0, paye: 0, net: 54000 },
    { month: '2027-03', days: 21, gross: 63000, pension: 0, nhf: 0, paye: 0, net: 63000 },
  ],
  SF001: [
    { month: '2027-01', days: 31, gross: 420000, pension: 32000, nhf: 6250, paye: 45815, net: 335935 },
    { month: '2027-02', days: 28, gross: 420000, pension: 32000, nhf: 6250, paye: 45815, net: 335935 },
    { month: '2027-03', days: 31, gross: 420000, pension: 32000, nhf: 6250, paye: 45815, net: 335935 },
  ],
  SF007: [
    { month: '2027-02', days: 28, gross: 288000, pension: 23040, nhf: 0, paye: 27494, net: 237466 },
    { month: '2027-03', days: 31, gross: 288000, pension: 23040, nhf: 0, paye: 27494, net: 237466 },
  ],
  CW005: [
    { month: '2027-01', days: 8, gross: 56000, pension: 0, nhf: 0, paye: 0, net: 56000 },
  ],
  CW003: [
    { month: '2027-01', days: 12, gross: 72000, pension: 0, nhf: 0, paye: 0, net: 72000 },
    { month: '2027-02', days: 22, gross: 132000, pension: 0, nhf: 0, paye: 8900, net: 123100 },
    { month: '2027-03', days: 23, gross: 138000, pension: 0, nhf: 0, paye: 9800, net: 128200 },
  ],
  SF013: [
    { month: '2027-01', days: 31, gross: 280000, pension: 22400, nhf: 4375, paye: 28080.5, net: 225144.5 },
    { month: '2027-02', days: 28, gross: 280000, pension: 22400, nhf: 4375, paye: 28080.5, net: 225144.5 },
    { month: '2027-03', days: 31, gross: 280000, pension: 22400, nhf: 4375, paye: 28080.5, net: 225144.5 },
  ],
  SF006: [
    { month: '2027-01', days: 15, gross: 339677.42, pension: 26012.9, nhf: 0, paye: 31759.61, net: 281904.91 },
  ],
  CW004: [

  ],
  SF011: [
    { month: '2027-01', days: 31, gross: 240000, pension: 19200, nhf: 0, paye: 23120, net: 197680 },
    { month: '2027-02', days: 28, gross: 240000, pension: 19200, nhf: 0, paye: 23120, net: 197680 },
    { month: '2027-03', days: 31, gross: 240000, pension: 19200, nhf: 0, paye: 23120, net: 197680 },
  ],
  SF005: [
    { month: '2027-01', days: 14, gross: 224000, pension: 17920, nhf: 3500, paye: 17387, net: 185193 },
    { month: '2027-02', days: 28, gross: 496000, pension: 39680, nhf: 7750, paye: 59642.6, net: 388927.4 },
    { month: '2027-03', days: 31, gross: 496000, pension: 39680, nhf: 7750, paye: 59642.6, net: 388927.4 },
  ],
  SF014: [
    { month: '2027-03', days: 31, gross: 320000, pension: 25600, nhf: 5000, paye: 34592, net: 254808 },
  ],
  SF008: [

  ],
  SF010: [
    { month: '2027-01', days: 31, gross: 152000, pension: 12160, nhf: 0, paye: 9476, net: 130364 },
    { month: '2027-02', days: 28, gross: 152000, pension: 12160, nhf: 0, paye: 9476, net: 130364 },
    { month: '2027-03', days: 31, gross: 176000, pension: 14080, nhf: 0, paye: 12788, net: 149132 },
  ],
  SF002: [
    { month: '2027-01', days: 31, gross: 70000, pension: 2400, nhf: 0, paye: 0, net: 67600 },
    { month: '2027-02', days: 28, gross: 70000, pension: 2400, nhf: 0, paye: 0, net: 67600 },
    { month: '2027-03', days: 31, gross: 70000, pension: 2400, nhf: 0, paye: 0, net: 67600 },
  ],
  SF003: [
    { month: '2027-01', days: 31, gross: 2800000, pension: 192000, nhf: 0, paye: 501090, net: 2106910 },
    { month: '2027-02', days: 28, gross: 2800000, pension: 192000, nhf: 0, paye: 501090, net: 2106910 },
    { month: '2027-03', days: 19, gross: 1716129.04, pension: 117677.42, nhf: 0, paye: 279424.84, net: 1319026.78 },
  ],
  CW001: [
    { month: '2027-01', days: 22, gross: 143000, pension: 0, nhf: 0, paye: 11450, net: 131550 },
    { month: '2027-02', days: 20, gross: 130000, pension: 0, nhf: 0, paye: 9500, net: 120500 },
    { month: '2027-03', days: 23, gross: 149500, pension: 0, nhf: 0, paye: 12425, net: 137075 },
  ],
  CW006: [
    { month: '2027-01', days: 22, gross: 132000, pension: 0, nhf: 0, paye: 9800, net: 122200 },
    { month: '2027-02', days: 24, gross: 144000, pension: 0, nhf: 0, paye: 11600, net: 132400 },
    { month: '2027-03', days: 22, gross: 132000, pension: 0, nhf: 0, paye: 9800, net: 122200 },
  ],
  SF004: [
    { month: '2027-01', days: 31, gross: 7000000, pension: 480000, nhf: 0, paye: 1457500, net: 5062500 },
    { month: '2027-02', days: 28, gross: 7000000, pension: 480000, nhf: 0, paye: 1457500, net: 5062500 },
    { month: '2027-03', days: 31, gross: 7000000, pension: 480000, nhf: 0, paye: 1457500, net: 5062500 },
  ],
  CW007: [
    { month: '2027-02', days: 15, gross: 90000, pension: 0, nhf: 0, paye: 3500, net: 86500 },
    { month: '2027-03', days: 22, gross: 132000, pension: 0, nhf: 0, paye: 9800, net: 122200 },
  ],
  SF009: [
    { month: '2027-02', days: 28, gross: 416000, pension: 33280, nhf: 6500, paye: 50219.6, net: 326000.4 },
    { month: '2027-03', days: 31, gross: 416000, pension: 33280, nhf: 6500, paye: 50219.6, net: 326000.4 },
  ],
};

export const RUNS: readonly RunDetails[] = [
  { totals: { month: '2027-01', people: 14, gross: 11988677.42, paye: 2135478.11, pension: 1809209.03, nhf: 14125, net: 9034981.41, employerCost: 12993793.55 }, departments: [ { department: 'Operations', people: 2, gross: 7070000, paye: 1457500, employerCost: 7673000 }, { department: 'Sales', people: 4, gross: 3571677.42, paye: 570406.11, employerCost: 3887393.55 }, { department: 'Finance', people: 2, gross: 660000, paye: 68935, employerCost: 724000 }, { department: 'Warehouse', people: 5, gross: 463000, paye: 21250, employerCost: 463000 }, { department: 'HR', people: 1, gross: 224000, paye: 17387, employerCost: 246400 } ] },
  { totals: { month: '2027-02', people: 15, gross: 12712000, paye: 2235937.7, pension: 1926360, nhf: 24875, net: 9595027.3, employerCost: 13782200 }, departments: [ { department: 'Operations', people: 2, gross: 7070000, paye: 1457500, employerCost: 7673000 }, { department: 'Sales', people: 3, gross: 3232000, paye: 538646.5, employerCost: 3515200 }, { department: 'Finance', people: 3, gross: 948000, paye: 96429, employerCost: 1040800 }, { department: 'HR', people: 2, gross: 912000, paye: 109862.2, employerCost: 1003200 }, { department: 'Warehouse', people: 5, gross: 550000, paye: 33500, employerCost: 550000 } ] },
  { totals: { month: '2027-03', people: 16, gross: 12036629.04, paye: 2060501.54, pension: 1821054.2, nhf: 29875, net: 9136895.08, employerCost: 13048325.82 }, departments: [ { department: 'Operations', people: 2, gross: 7070000, paye: 1457500, employerCost: 7673000 }, { department: 'Sales', people: 4, gross: 2492129.04, paye: 354885.34, employerCost: 2716825.82 }, { department: 'Finance', people: 3, gross: 948000, paye: 96429, employerCost: 1040800 }, { department: 'HR', people: 2, gross: 912000, paye: 109862.2, employerCost: 1003200 }, { department: 'Warehouse', people: 5, gross: 614500, paye: 41825, employerCost: 614500 } ] },
];
