import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { FormField } from '../form-field/form-field';

@Component({
  selector: 'app-text-field',
  imports: [ReactiveFormsModule],
  templateUrl: './text-field.html',
  styleUrl: '../form-field/form-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextField extends FormField {
  readonly type = input<'text' | 'email' | 'tel' | 'password'>('text');

  protected readonly revealed = signal(false);
  protected readonly inputType = computed(() => (this.revealed() ? 'text' : this.type()));
  /** Emails, phone numbers and passwords are written from left to right in every language. */
  protected readonly direction = computed(() => (this.type() === 'text' ? 'auto' : 'ltr'));
}
