import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  signal,
  untracked,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePicker } from 'primeng/datepicker';
import { dateOf, dayOf, toDay } from '../../forms/days';
import { FormField } from '../form-field/form-field';

/** A day, written or chosen from a calendar. The form gets it as 2026-12-31, or an empty text. */
@Component({
  selector: 'app-date-field',
  imports: [FormsModule, DatePicker],
  templateUrl: './date-field.html',
  styleUrl: './date-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DateField extends FormField {
  protected readonly date = signal<Date | null>(null);

  /** PrimeNG has no inputs for these. Its names for the month and the year would hide which ones they are. */
  protected readonly attributes = computed(() => ({
    selectMonth: { 'aria-label': null },
    selectYear: { 'aria-label': null },
    pcInputText: {
      root: {
        dir: 'ltr',
        'aria-invalid': this.error() !== null,
        'aria-describedby': this.describedBy(),
      },
    },
  }));

  constructor() {
    super();
    effect((onCleanup) => {
      const control = this.control();
      let used = true;
      const read = () => {
        // The same day stays as it is, because somebody may still be writing it.
        if (used && textOf(this.date()) !== control.value) {
          const day = toDay(control.value);
          this.date.set(day ? dateOf(day) : null);
        }
      };
      // A page may set the form in an effect, which must not run again when the day changes.
      const show = () => untracked(read);
      show();
      // Also hears of changes without an event, like every other field.
      control.registerOnChange(show);
      onCleanup(() => (used = false));
    });
  }

  protected choose(date: Date | null): void {
    this.date.set(date);
    this.control().setValue(textOf(date));
    this.control().markAsDirty();
  }

  /** Opening the calendar isn't leaving the field. */
  protected leave(open: boolean | null | undefined): void {
    if (!open) {
      this.control().markAsTouched();
      this.announceError();
    }
  }
}

function textOf(date: Date | null): string {
  return date ? dayOf(date) : '';
}
