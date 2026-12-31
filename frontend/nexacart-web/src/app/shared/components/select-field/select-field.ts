import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Select } from 'primeng/select';
import { FormField } from '../form-field/form-field';

export interface SelectOption {
  readonly value: string;
  readonly label: string;
}

/** From this many options on, people can search in them. */
const SEARCHABLE_FROM = 12;

/** A choice from a list. */
@Component({
  selector: 'app-select-field',
  imports: [ReactiveFormsModule, Select],
  templateUrl: './select-field.html',
  styleUrl: './select-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SelectField extends FormField {
  readonly options = input.required<readonly SelectOption[]>();
  /** Starts with an empty choice, for fields without a sensible default. */
  readonly placeholder = input(false);

  /** What doesn't have to be chosen can be emptied again. */
  protected readonly choices = computed(() =>
    this.placeholder() && !this.required()
      ? [{ value: '', label: this.t('form.choose') }, ...this.options()]
      : [...this.options()],
  );
  protected readonly searchable = computed(() => this.options().length >= SEARCHABLE_FROM);
  /** PrimeNG has no inputs for these. The one that gets the focus is its label. */
  protected readonly attributes = computed(() => ({
    label: {
      name: this.name(),
      'aria-invalid': this.error() !== null,
      'aria-describedby': this.describedBy(),
      'aria-required': this.required(),
    },
    // It does the same as the label, and nobody can reach it with the keyboard.
    dropdown: { 'aria-hidden': true },
  }));
}
