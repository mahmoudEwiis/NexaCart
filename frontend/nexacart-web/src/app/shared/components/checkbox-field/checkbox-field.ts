import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { FormField } from '../form-field/form-field';

/** Something that is on or off. */
@Component({
  selector: 'app-checkbox-field',
  imports: [ReactiveFormsModule],
  template: `
    <label>
      <input
        type="checkbox"
        [id]="name()"
        [attr.name]="name()"
        [formControl]="control()"
        [attr.aria-describedby]="describedBy()"
      />
      {{ t(label()) }}
    </label>
    @if (hint(); as text) {
      <p id="{{ name() }}-hint">{{ t(text) }}</p>
    }
  `,
  styles: `
    label {
      display: inline-flex;
      align-items: center;
      gap: 0.625rem;
      min-block-size: 2.75rem;
      font-weight: 500;
      cursor: pointer;
    }

    input {
      inline-size: 1.25rem;
      block-size: 1.25rem;
      margin: 0;
      accent-color: var(--brand);
      cursor: inherit;
    }

    p {
      color: var(--ink-soft);
      font-size: 0.875rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CheckboxField extends FormField<boolean> {}
