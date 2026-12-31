import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { FormField } from '../form-field/form-field';

export interface SelectOption {
  readonly value: string;
  readonly label: string;
}

/** A choice from a short list. Uses the browser's own picker, which suits every phone. */
@Component({
  selector: 'app-select-field',
  imports: [ReactiveFormsModule],
  template: `
    <label [attr.for]="name()">{{ t(label()) }}</label>
    <div class="box">
      <select
        [id]="name()"
        [attr.name]="name()"
        [formControl]="control()"
        [attr.autocomplete]="autocomplete()"
        [attr.required]="required() ? '' : null"
        [attr.aria-invalid]="error() !== null"
        [attr.aria-describedby]="describedBy()"
        (blur)="announceError()"
      >
        @if (placeholder()) {
          <option value="">{{ t('form.choose') }}</option>
        }
        @for (option of options(); track option.value) {
          <option [value]="option.value">{{ option.label }}</option>
        }
      </select>
    </div>
    @if (hint(); as text) {
      <p class="hint" id="{{ name() }}-hint">{{ t(text) }}</p>
    }
    @if (error(); as text) {
      <p class="error" id="{{ name() }}-error">{{ t(text) }}</p>
    }
  `,
  styleUrl: '../form-field/form-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SelectField extends FormField {
  readonly options = input.required<readonly SelectOption[]>();
  /** Starts with an empty choice, for fields without a sensible default. */
  readonly placeholder = input(false);
}
