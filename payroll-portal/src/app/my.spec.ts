import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { FakeApi, provideFakeApi } from '../testing/fake-api';
import { SignInPage } from './auth/sign-in-page';
import { NewEmployeePage } from './pages/new-employee-page';

// Week 13: a test of your own, about the form
describe('my own test', () => {
  it('asks for a salary again when HR has changed their mind', async () => {
    TestBed.configureTestingModule({
      providers: [...provideFakeApi(), provideRouter([])],
    });
    TestBed.inject(FakeApi).checksTokens = false;
    const fixture = TestBed.createComponent(NewEmployeePage);
    const page = fixture.nativeElement as HTMLElement;
    const seen: string[] = [];
    for (const kind of ['#salaried', '#daily', '#salaried']) {
      page.querySelector<HTMLInputElement>(kind)?.click();
      await fixture.whenStable();
      seen.push(['#basic', '#daily-rate']
        .filter((id) => page.querySelector(id)).join(' '));
    }
    expect(seen).toEqual(['#basic', '#daily-rate', '#basic']);
  });
});

// Week 14's, about an API that is away
describe('my own test of Week 14', () => {
  it('keeps what you typed when there is no answer', async () => {
    TestBed.configureTestingModule({
      providers: [...provideFakeApi(), provideRouter([])],
    });
    TestBed.inject(FakeApi).offline = true;
    const fixture = TestBed.createComponent(SignInPage);
    const page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    const box = page.querySelector<HTMLInputElement>('#user-name');
    box!.value = 'tunde.pay';
    page.querySelector<HTMLInputElement>('#password')!.value = 'anything';
    page.querySelector('form')
      ?.dispatchEvent(new Event('submit', { cancelable: true }));
    await fixture.whenStable();
    expect(page.querySelector('[role=alert]')?.textContent)
      .toContain('No answer');
    expect(box?.value).toBe('tunde.pay');
  });
});
