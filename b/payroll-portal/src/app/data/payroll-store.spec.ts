import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { firstValueFrom, Observable } from 'rxjs';
import { FakeApi, provideFakeApi } from '../../testing/fake-api';
import { Session } from '../auth/session';
import { NewRun } from './models';
import { PayrollStore } from './payroll-store';

// Friday: one place for what the pages share

const APRIL: NewRun = { month: '2027-04', timesheets: [] };

function setUp() {
  TestBed.configureTestingModule({
    providers: [...provideFakeApi(), provideRouter([])],
  });
  const api = TestBed.inject(FakeApi);
  api.checksTokens = false;
  const signIn = (who: string) => {
    const person = FakeApi.people[who];
    TestBed.inject(Session).start(person, api.issue(person));
  };
  signIn('tunde.pay');
  return { api, signIn, store: TestBed.inject(PayrollStore) };
}

const answer = <T>(question: Observable<T>) => firstValueFrom(question);
const months = (store: PayrollStore) => store.runs()?.map((r) => r.month);

describe('the store, reading', () => {
  it('knows nothing until somebody asks', () => {
    const { api, store } = setUp();
    expect([store.runs(), store.latest(), store.departments()])
      .toEqual([null, null, null]);
    expect(api.asked).toEqual([]);
  });

  it('asks the API once, and keeps the answer', async () => {
    const { api, store } = setUp();
    await answer(store.loadRuns());
    await answer(store.loadRuns());
    await answer(store.loadDepartments());
    await answer(store.loadDepartments());
    expect(api.asked).toEqual(['GET /api/runs', 'GET /api/departments']);
    expect(store.latest()?.month).toBe('2027-03');
  });

  it('is empty for the next person', async () => {
    const { signIn, store } = setUp();
    await answer(store.loadRuns());
    expect(months(store)?.length).toBe(3);
    signIn('amina.hr');
    expect(store.runs()).toBeNull();
  });

  it('throws an answer away that comes after its person left', async () => {
    const { signIn, store } = setUp();
    const late = answer(store.loadRuns());
    signIn('amina.hr');
    expect((await late).length).toBe(3); // it did come
    expect(store.runs()).toBeNull();
  });
});

describe('the store, changing', () => {
  it('has the new month, without asking for the list again', async () => {
    const { api, store } = setUp();
    await answer(store.loadRuns());
    const before = store.runs();
    await answer(store.payMonth(APRIL));
    expect(months(store))
      .toEqual(['2027-01', '2027-02', '2027-03', '2027-04']);
    expect(store.latest()?.month).toBe('2027-04');
    expect(before?.length).toBe(3); // a new array: the old one is as it was
    expect(api.asked).toEqual(['GET /api/runs', 'POST /api/runs']);
  });

  it('does not pretend to know the list when it never asked', async () => {
    const { store } = setUp();
    await answer(store.payMonth(APRIL));
    expect([store.runs(), store.notice()])
      .toEqual([null, 'April 2027 is paid']);
  });

  it('changes nothing when the API says no', async () => {
    const { api, store } = setUp();
    await answer(store.loadRuns());
    api.refusal = { status: 409, problem: { title: 'No', code: 'run.paid' } };
    await expect(answer(store.payMonth(APRIL))).rejects.toThrow();
    expect([months(store)?.length, store.notice()]).toEqual([3, null]);
  });

  it('says what was saved, until somebody closes it', async () => {
    const { store } = setUp();
    await answer(store.updateEmployee('SF001',
      { name: 'Amaka Obi', department: 'Sales', annualRent: 0 }));
    const said = store.notice();
    store.dismiss();
    expect([said, store.notice()])
      .toEqual(['Saved the changes to SF001', null]);
  });
});
