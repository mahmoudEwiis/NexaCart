import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { FormField } from '../form-field/form-field';

@Component({
  selector: 'app-text-field',
  imports: [ReactiveFormsModule, ButtonDirective, InputText],
  templateUrl: './text-field.html',
  styleUrl: './text-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextField extends FormField {
  /** A code is a text for computers, such as a part of an address. */
  readonly type = input<
    'text' | 'email' | 'tel' | 'password' | 'date' | 'code' | 'digits' | 'decimal'
  >('text');

  /** Which keyboard phones show. */
  protected readonly inputMode = computed(
    () => ({ digits: 'numeric', decimal: 'decimal' })[this.type() as string] ?? null,
  );
  protected readonly revealed = signal(false);
  protected readonly inputType = computed(() => {
    const type = this.type();
    return this.revealed() || type === 'code' || type === 'digits' || type === 'decimal'
      ? 'text'
      : type;
  });
  /** Everything except ordinary text is written from left to right in every language. */
  protected readonly direction = computed(() => (this.type() === 'text' ? 'auto' : 'ltr'));
}
