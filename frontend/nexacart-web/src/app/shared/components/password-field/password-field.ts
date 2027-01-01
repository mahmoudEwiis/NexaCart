import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  computed,
  effect,
  input,
  signal,
} from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Password } from 'primeng/password';
import { hasLetterAndNumber, isLongPassword } from '../../forms/validators';
import { FormField } from '../form-field/form-field';

/** A password, which the user can show. A new one comes with what it needs, ticked while writing. */
@Component({
  selector: 'app-password-field',
  imports: [ReactiveFormsModule, ButtonDirective, Password],
  templateUrl: './password-field.html',
  styleUrl: './password-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PasswordField extends FormField {
  /** To choose one, not to sign in with it. */
  readonly isNew = input(false, { transform: booleanAttribute });

  protected readonly revealed = signal(false);
  private readonly value = signal('');

  protected readonly rules = computed(
    () =>
      [
        { label: 'field.password.length', met: isLongPassword(this.value()) },
        { label: 'field.password.mix', met: hasLetterAndNumber(this.value()) },
      ] as const,
  );
  protected override readonly describedBy = computed(
    () =>
      [this.isNew() ? `${this.name()}-rules` : '', this.error() ? `${this.name()}-error` : '']
        .filter(Boolean)
        .join(' ') || null,
  );

  /** PrimeNG has no settings for these, and its own button to show the password is not for the keyboard. */
  protected readonly attributes = computed(() => ({
    pcInputText: {
      root: {
        type: this.revealed() ? 'text' : 'password',
        dir: 'ltr',
        spellcheck: false,
        autocapitalize: 'none',
        'aria-invalid': String(this.error() !== null),
        'aria-describedby': this.describedBy(),
      },
    },
  }));

  constructor() {
    super();
    effect((onCleanup) => {
      const control = this.control();
      this.value.set(control.value);
      const subscription = control.valueChanges.subscribe((value) => this.value.set(value));
      onCleanup(() => subscription.unsubscribe());
    });
  }
}
