import { Pipe, PipeTransform } from '@angular/core';
import { naira } from '../data/format';

// {{ 420000 | naira }} -> ₦420,000.00
@Pipe({ name: 'naira' })
export class NairaPipe implements PipeTransform {
  transform(amount: number): string {
    return naira(amount);
  }
}
