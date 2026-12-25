import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Status } from '../data/models';
import { EMPLOYEES } from '../../testing/sample-data';
import { EmployeeTable } from './employee-table';
import { Pager } from './pager';
import { StatusBadge } from './status-badge';

// Wednesday: one component at a time, drawn in a pretend browser (jsdom)

beforeEach(() => {
  TestBed.configureTestingModule({ providers: [provideRouter([])] });
});

describe('StatusBadge', () => {
  async function badge(status: Status) {
    const fixture = TestBed.createComponent(StatusBadge);
    fixture.componentRef.setInput('status', status);
    await fixture.whenStable();
    return fixture;
  }

  it('shows the status', async () => {
    const page = (await badge('Active')).nativeElement as HTMLElement;
    expect(page.textContent?.trim()).toBe('Active');
  });

  it('has a colour for each status', async () => {
    const colours: string[] = [];
    for (const status of ['Active', 'Suspended', 'Exited'] as const) {
      const page = (await badge(status)).nativeElement as HTMLElement;
      colours.push(page.querySelector('span')?.className ?? 'none');
    }
    expect(colours).toEqual(['badge green', 'badge amber', 'badge grey']);
  });

  it('follows when the status changes', async () => {
    const fixture = await badge('Active');
    fixture.componentRef.setInput('status', 'Exited');
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('.grey')?.textContent).toBe('Exited');
  });
});

describe('EmployeeTable', () => {
  async function table(count: number) {
    const fixture = TestBed.createComponent(EmployeeTable);
    fixture.componentRef.setInput('employees', EMPLOYEES.slice(0, count));
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('has a row for each person', async () => {
    expect((await table(3)).querySelectorAll('tbody tr').length).toBe(3);
  });

  it('shows staff id, name, department, kind and status', async () => {
    const cells = (await table(2)).querySelectorAll('tbody tr:last-child td');
    expect([...cells].map((c) => c.textContent?.trim())).toEqual([
      'SF001', 'Amaka Obi', 'Finance', 'Salaried', 'Active',
    ]);
  });

  it('links the name to the person', async () => {
    const link = (await table(2)).querySelector('tr:last-child a');
    expect(link?.getAttribute('href')).toBe('/employees/SF001');
  });

  it('says so when there is nobody', async () => {
    expect((await table(0)).querySelector('tbody')?.textContent?.trim())
      .toBe('Nobody matches this search.');
  });
});

describe('Pager', () => {
  async function pager(page: number, totalPages: number) {
    const fixture = TestBed.createComponent(Pager);
    fixture.componentRef.setInput('page', page);
    fixture.componentRef.setInput('totalPages', totalPages);
    const asked: number[] = [];
    fixture.componentInstance.pageChange.subscribe((p) => asked.push(p));
    await fixture.whenStable();
    const page$ = fixture.nativeElement as HTMLElement;
    return { asked, page: page$, buttons: page$.querySelectorAll('button') };
  }

  it('says where you are', async () => {
    expect((await pager(2, 3)).page.textContent).toContain('Page 2 of 3');
  });

  it('asks its parent for the next and the previous page', async () => {
    const { asked, buttons } = await pager(2, 3);
    buttons[1]?.click();
    buttons[0]?.click();
    expect(asked).toEqual([3, 1]);
  });

  it('stops at both ends', async () => {
    const disabled = async (page: number) =>
      [...(await pager(page, 3)).buttons].map((b) => b.disabled);
    expect(await disabled(1)).toEqual([true, false]);
    expect(await disabled(3)).toEqual([false, true]);
  });
});
