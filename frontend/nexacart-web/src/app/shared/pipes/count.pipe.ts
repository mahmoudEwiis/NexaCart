import { Pipe, PipeTransform } from '@angular/core';

/** A number that fits in a badge. */
@Pipe({ name: 'count' })
export class CountPipe implements PipeTransform {
  transform(count: number): string {
    return count > 99 ? '99+' : String(count);
  }
}
