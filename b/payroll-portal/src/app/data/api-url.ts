import { InjectionToken } from '@angular/core';

// Where the payroll API is. main.ts gives it the value from config.json; the
// tests get '/api'.
export const API_URL = new InjectionToken<string>('API_URL', {
  factory: () => '/api',
});
