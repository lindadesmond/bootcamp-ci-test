import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { Observable, of, throwError } from 'rxjs';
import { PayrollApi } from '../data/payroll-api';
import { messageFor } from './messages';
import { showInForm } from './server-errors';
import { staffIdFree } from './staff-id-free';
import {
  confirmed,
  minimumWage,
  notBlank,
  staffIdFormat,
  wholeNumber,
} from './validators';

// Wednesday: rules of our own. A validator is a function, so most of these
// tests need no page, no component and no Angular at all.

describe('the validators', () => {
  it('know that spaces are not a name', () => {
    const answers = ['   ', 'Amaka', ''].map((v) =>
      notBlank(new FormControl(v)));
    expect(answers).toEqual([{ notBlank: true }, null, null]);
  });

  it('know what a staff id looks like', () => {
    const good = ['SF015', 'CW001', ''];
    const bad = ['sf015', 'SF15', 'SF0155', ' SF015', 'S1015'];
    expect(good.map((v) => staffIdFormat(new FormControl(v))))
      .toEqual([null, null, null]);
    expect(bad.filter((v) => staffIdFormat(new FormControl(v)) === null))
      .toEqual([]);
    expect(staffIdFormat(new FormControl('sf015')))
      .toEqual({ staffIdFormat: true });
  });

  it('take whole days only', () => {
    expect([20, 0, null, 2.5].map((v) => wholeNumber(new FormControl(v))))
      .toEqual([null, null, null, { wholeNumber: true }]);
  });

  it('want a tick', () => {
    expect([true, false].map((v) => confirmed(new FormControl(v))))
      .toEqual([null, { confirmed: true }]);
  });
});

describe('minimumWage, a rule about four boxes', () => {
  const pay = (basic: number | null, housing: number | null) =>
    new FormGroup({
      basic: new FormControl(basic), housing: new FormControl(housing),
      transport: new FormControl(5_000), other: new FormControl(0),
    }, { validators: minimumWage(70_000) });

  it('adds them up, and says by how much it is wrong', () => {
    expect(pay(40_000, 20_000).errors)
      .toEqual({ minimumWage: { least: 70_000, total: 65_000 } });
  });

  it('is content with exactly the minimum, and with an empty box', () => {
    const group = pay(null, null);
    expect(group.errors).toBeNull(); // "required" speaks about that one
    group.patchValue({ basic: 40_000 });
    expect(group.hasError('minimumWage')).toBe(true);
    group.patchValue({ housing: 25_000 });
    expect(group.errors).toBeNull();
  });
});

describe('messageFor', () => {
  it('has no message when nothing is wrong', () => {
    expect(messageFor(null)).toBeNull();
  });

  it('uses the numbers of the rule', () => {
    const says = (value: unknown, rule: (typeof Validators)['required']) =>
      messageFor(new FormControl(value, rule).errors);
    expect([
      says('', Validators.required),
      says('A', Validators.minLength(2)),
      says(-1, Validators.min(0)),
    ]).toEqual(['Fill this in', 'At least 2 characters', 'Not less than 0']);
    expect(messageFor({ minimumWage: { least: 70_000, total: 65_000 } }))
      .toBe('₦65,000.00 a month is less than the minimum wage, ₦70,000.00');
  });

  it('still says something about a rule it does not know', () => {
    expect(messageFor({ newRule: true })).toBe('This is not right');
  });
});

describe('staffIdFree, a rule that asks the API', () => {
  const pause = (ms: number) => new Promise((done) => setTimeout(done, ms));
  const box = (answer: (id: string) => Observable<boolean>) => {
    const asked: string[] = [];
    const api = {
      isStaffIdFree: (id: string) => {
        asked.push(id);
        return answer(id);
      },
    } as unknown as PayrollApi;
    const control = new FormControl('', {
      nonNullable: true,
      validators: staffIdFormat,
      asyncValidators: staffIdFree(api),
    });
    return { asked, control };
  };

  it('is pending, then says who has it already', async () => {
    const { control } = box((id) => of(id !== 'SF001'));
    control.setValue('SF001');
    expect(control.status).toBe('PENDING');
    await pause(350);
    expect(control.errors).toEqual({ staffIdTaken: 'SF001' });
  });

  it('asks once, and only about a whole staff id', async () => {
    const { asked, control } = box(() => of(true));
    for (const typed of ['S', 'SF', 'SF0', 'SF01', 'SF014', 'SF015']) {
      control.setValue(typed);
    }
    await pause(350);
    expect(asked).toEqual(['SF015']);
    expect(control.status).toBe('VALID');
  });

  it('does not stop anybody when the API does not answer', async () => {
    const { asked, control } =
      box(() => throwError(() => new Error('no network')));
    control.setValue('SF015');
    await pause(350);
    expect([asked.length, control.status]).toEqual([1, 'VALID']);
  });
});

describe('showInForm, the "no" of the API', () => {
  const answer = (status: number, error: unknown) =>
    new HttpErrorResponse({ status, error });
  const form = () => new FormGroup({
    staffId: new FormControl('SF001'),
    salary: new FormGroup({ basic: new FormControl(0) }),
  });

  it('goes next to the box it is about', () => {
    const f = form();
    const done = showInForm(f, answer(409, {
      title: 'there is already an employee SF001', code: 'employee.exists',
    }));
    expect(done).toBe(true);
    expect(messageFor(f.controls.staffId.errors))
      .toBe('There is already an employee SF001');
    f.controls.staffId.setValue('SF015'); // about the OLD value: gone
    expect(f.valid).toBe(true);
  });

  it('finds a box inside a group', () => {
    const f = form();
    showInForm(f, answer(400, { errors: { 'Salary.Basic': ['Too small'] } }));
    expect(f.get('salary.basic')?.errors).toEqual({ server: 'Too small' });
    expect(f.get('salary.basic')?.touched).toBe(true);
  });

  it('says false when no box is the right one', () => {
    const problem = { title: 'Something else', code: 'employee.new' };
    expect([
      showInForm(form(), answer(409, problem)),
      showInForm(form(), answer(0, null)),
      showInForm(form(), new Error('ours')),
    ]).toEqual([false, false, false]);
  });
});
