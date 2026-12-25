import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { retry, throwError, timeout, timer } from 'rxjs';

export const PATIENCE = 20_000; // milliseconds for one try
const PAUSES = [500, 1500]; // before the second try and the third

// 0: the network blinked. 502, 503, 504: the API is starting again.
// The others are ANSWERS: asking again gives the same one.
const PASSING = [0, 502, 503, 504];

// Asks again by itself, but only to READ. A POST that got no answer may have
// arrived: sending it twice could pay twice.
export const retryReads: HttpInterceptorFn = (request, next) => {
  if (request.method !== 'GET') {
    return next(request);
  }
  return next(request).pipe(
    timeout(PATIENCE),
    retry({
      count: PAUSES.length,
      delay: (error: unknown, tries) =>
        error instanceof HttpErrorResponse && PASSING.includes(error.status)
          ? timer(PAUSES[tries - 1])
          : throwError(() => error),
    }),
  );
};
