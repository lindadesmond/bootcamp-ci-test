import { ActivatedRouteSnapshot, Routes } from '@angular/router';
import { monthName } from './data/format';
import {
  allow,
  home,
  monthMatches,
  staffIdMatches,
} from './routing/guards';

// Which address shows which page. The router takes the FIRST route that
// matches, so '**' (anything) is last. import(...) loads a page's code only
// when somebody opens it: a lazy route.
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: home },
  {
    path: 'sign-in',
    title: 'Sign in',
    loadComponent: () =>
      import('./auth/sign-in-page').then((m) => m.SignInPage),
  },
  {
    path: 'employees',
    title: 'Employees',
    canActivate: [allow('readStaff')],
    loadComponent: () =>
      import('./pages/employees-page').then((m) => m.EmployeesPage),
  },
  // Week 13: the forms. 'employees/new' is no staff id, so
  // staffIdMatches would never take it for one.
  {
    path: 'employees/new',
    title: 'Add an employee',
    canActivate: [allow('changeStaff')],
    loadComponent: () =>
      import('./pages/new-employee-page').then((m) => m.NewEmployeePage),
  },
  {
    path: 'employees/:staffId/edit',
    title: (route: ActivatedRouteSnapshot) =>
      `Edit ${route.params['staffId']}`,
    canMatch: [staffIdMatches],
    canActivate: [allow('changeStaff')],
    loadComponent: () =>
      import('./pages/edit-employee-page').then((m) => m.EditEmployeePage),
  },
  {
    path: 'employees/:staffId',
    title: (route: ActivatedRouteSnapshot) =>
      `Employee ${route.params['staffId']}`,
    canMatch: [staffIdMatches],
    canActivate: [allow('readStaff')],
    loadComponent: () =>
      import('./pages/employee-page').then((m) => m.EmployeePage),
  },
  {
    path: 'runs',
    title: 'Pay runs',
    canActivate: [allow('readPay')],
    loadComponent: () =>
      import('./pages/runs-page').then((m) => m.RunsPage),
  },
  {
    path: 'runs/new',
    title: 'Pay a month',
    canActivate: [allow('changePay')],
    loadComponent: () =>
      import('./pages/new-run-page').then((m) => m.NewRunPage),
  },
  {
    path: 'runs/:month',
    title: (route: ActivatedRouteSnapshot) =>
      monthName(route.params['month']),
    canMatch: [monthMatches],
    canActivate: [allow('readPay')],
    loadComponent: () =>
      import('./pages/run-page').then((m) => m.RunPage),
  },
  {
    path: 'my-payslips',
    title: 'My payslips',
    canActivate: [allow('ownPay')],
    loadComponent: () =>
      import('./pages/my-payslips-page').then((m) => m.MyPayslipsPage),
  },
  {
    path: 'not-allowed',
    title: 'Not allowed',
    loadComponent: () =>
      import('./pages/denied-page').then((m) => m.DeniedPage),
  },
  {
    path: '**',
    title: 'Not found',
    loadComponent: () =>
      import('./pages/not-found-page').then((m) => m.NotFoundPage),
  },
];
