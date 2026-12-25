import { HttpClient } from '@angular/common/http';
import {
  ErrorHandler,
  inject,
  Injectable,
  Injector,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { Session } from '../auth/session';
import { API_URL } from '../data/api-url';

const MOST = 5; // reports for each time the portal is opened

// The last net (Week 14). Angular calls handleError for every error that
// nobody caught: in a template, a click, a promise. That is a mistake of
// OURS, so: say so to the person, and tell the API.
@Injectable({ providedIn: 'root' })
export class PortalErrorHandler implements ErrorHandler {
  private readonly injector = inject(Injector);
  private readonly sent = new Set<string>();

  private readonly current = signal<string | null>(null);
  readonly reference = this.current.asReadonly(); // the banner reads it

  handleError(error: unknown): void {
    // First of all: the console keeps the whole story, for us
    console.error(error);
    const reference = crypto.randomUUID().replaceAll('-', '');
    this.current.set(reference.slice(0, 8));
    this.report(error, reference);
  }

  dismiss(): void {
    this.current.set(null);
  }

  // The same mistake comes sixty times a second when it is in a template:
  // each message goes once. And a report that fails is NOT reported.
  private report(error: unknown, reference: string): void {
    const message = textOf(error);
    if (this.sent.size >= MOST || this.sent.has(message)
      || this.injector.get(Session).accessToken === null) {
      return;
    }
    this.sent.add(message);
    this.injector.get(HttpClient)
      .post(`${this.injector.get(API_URL)}/client-errors`,
        // The path without ?search=...: that may be somebody's name
        { message, page: this.injector.get(Router).url.split('?')[0] },
        { headers: { 'X-Correlation-Id': reference } })
      .subscribe({ error: () => undefined });
  }
}

function textOf(error: unknown): string {
  const text = error instanceof Error
    ? `${error.name}: ${error.message}`
    : String(error);
  return text.slice(0, 300); // the API takes no more
}
