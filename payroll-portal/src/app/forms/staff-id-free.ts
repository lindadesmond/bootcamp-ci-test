import { AsyncValidatorFn, ValidationErrors } from '@angular/forms';
import { catchError, map, Observable, of, switchMap, timer } from 'rxjs';
import { PayrollApi } from '../data/payroll-api';

// Only the API knows which staff ids are taken: an ASYNC validator. It gives
// an Observable, and while that has not answered the control is 'pending'.
//
// Angular runs it only when the ordinary validators are content, and drops
// the old question at each new key. So timer(300) is a pause: an id that is
// still being typed is never asked.
export function staffIdFree(api: PayrollApi): AsyncValidatorFn {
  return (control): Observable<ValidationErrors | null> =>
    timer(300).pipe(
      switchMap(() => api.isStaffIdFree(control.value as string)),
      map((free) => (free ? null : { staffIdTaken: control.value })),
      // No answer? Do not stop the person here: the API checks again when
      // the form is saved, and its answer is the one that counts.
      catchError(() => of(null)),
    );
}
