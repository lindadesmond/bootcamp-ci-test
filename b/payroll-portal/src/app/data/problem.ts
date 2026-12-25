import { HttpErrorResponse } from '@angular/common/http';
import { TimeoutError } from 'rxjs';

// What a person reads when a question to the API fails: one sentence for
// each KIND of failure, and what to do. The API answers with ProblemDetails:
// { title, status, code?, correlationId }. With a `code`, the title is a
// sentence of our own payroll, written for people.
export function explain(error: unknown): string {
  if (error instanceof TimeoutError) {
    return 'The payroll takes too long. Try again in a minute.';
  }
  if (!(error instanceof HttpErrorResponse)) {
    return 'Something went wrong in this page.';
  }
  // 0: there is no answer that we may see. The network, the API is not
  // running, or CORS - a script cannot know which: look in the console
  if (error.status === 0) {
    return 'No answer. Check your connection, then try again.';
  }
  // 200, and still an error: this was not JSON. Often a wrong apiUrl: our
  // OWN server answers every unknown address with index.html
  if (error.status === 200) {
    return 'That was not an answer of the payroll. Tell the IT desk.';
  }
  const problem = error.error as { title?: string; code?: string } | null;
  if (problem?.code && problem.title) {
    return problem.title;
  }
  switch (error.status) {
    case 401:
      return 'You are not signed in.';
    case 403:
      return 'Your role may not see this.';
    case 404:
      return 'The payroll does not have this.';
    case 429:
      return 'Too many questions. Wait a minute, then try again.';
    case 502:
    case 503:
    case 504:
      return 'The payroll is not available. Try again in a minute.';
    default:
      return 'The payroll API has a problem. Try again in a minute.';
  }
}

// The number to read to the IT desk: they find the request in the log with
// it. Only when WE failed (5xx): nobody needs one for a mistyped staff id.
export function referenceOf(error: unknown): string | null {
  if (!(error instanceof HttpErrorResponse) || error.status < 500) {
    return null;
  }
  const problem = error.error as { correlationId?: string } | null;
  const id = error.headers.get('X-Correlation-Id') ?? problem?.correlationId;
  return id ? id.slice(0, 8) : null;
}
