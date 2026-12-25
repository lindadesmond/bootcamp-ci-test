import { HttpErrorResponse } from '@angular/common/http';
import { AbstractControl, FormGroup } from '@angular/forms';

// Which box one of the API's own codes is about (Week 9's Error codes)
const BOX_FOR_CODE: Record<string, string> = {
  'employee.exists': 'staffId',
  'employee.id': 'staffId',
  'employee.minimumWage': 'salary',
  'department.unknown': 'department',
  'month.paid': 'hireDate',
};

interface Problem {
  title?: string;
  code?: string;
  // From the DTO's attributes: { "Salary.Basic": ["..."] }
  errors?: Record<string, string[]>;
}

// Puts the API's "no" next to the box it is about. True: every reason has
// found its box. False: show the error at the top of the form as well.
export function showInForm(form: FormGroup, error: unknown): boolean {
  if (!(error instanceof HttpErrorResponse)) {
    return false;
  }
  const problem = error.error as Problem | null;
  const reasons: [string, string][] = Object.entries(problem?.errors ?? {})
    .map(([path, texts]) => [path, texts[0]]);
  if (problem?.code && problem.title) {
    reasons.push([BOX_FOR_CODE[problem.code] ?? '', sentence(problem.title)]);
  }
  const placed = reasons.map(([path, text]) => {
    const box = find(form, path);
    // The next key the person types runs the validators again, and this
    // error is gone: it was about the OLD value
    box?.setErrors({ server: text });
    box?.markAsTouched();
    return box !== null;
  });
  return placed.length > 0 && placed.every((found) => found);
}

// 'Salary.Basic' -> form.get('salary.basic')
function find(form: FormGroup, path: string): AbstractControl | null {
  return path === ''
    ? null
    : form.get(path.split('.').map(
        (part) => part.charAt(0).toLowerCase() + part.slice(1)));
}

function sentence(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1);
}
