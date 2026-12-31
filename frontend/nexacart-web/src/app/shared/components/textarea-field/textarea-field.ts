import { ChangeDetectionStrategy, Component } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { FormField } from '../form-field/form-field';

/** For texts of several lines. */
@Component({
  selector: 'app-textarea-field',
  imports: [ReactiveFormsModule],
  template: `
    <label [attr.for]="name()">{{ t(label()) }}</label>
    <div class="box">
      <textarea
        dir="auto"
        [id]="name()"
        [attr.name]="name()"
        [formControl]="control()"
        [attr.autocomplete]="autocomplete()"
        [attr.required]="required() ? '' : null"
        [attr.aria-invalid]="error() !== null"
        [attr.aria-describedby]="describedBy()"
        (blur)="announceError()"
      ></textarea>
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
export class TextareaField extends FormField {}
