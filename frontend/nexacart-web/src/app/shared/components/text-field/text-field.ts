import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { InputText } from 'primeng/inputtext';
import { FormField } from '../form-field/form-field';

@Component({
  selector: 'app-text-field',
  imports: [ReactiveFormsModule, InputText],
  templateUrl: './text-field.html',
  styleUrl: './text-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextField extends FormField {
  /** A code is a text for computers, such as a part of an address. */
  readonly type = input<'text' | 'email' | 'tel' | 'code' | 'digits' | 'decimal'>('text');

  /** In front of the text. Only for fields without a visible label. */
  readonly icon = input<string>();

  /** In place of the label in a field without a visible one, where the label would be too long. */
  readonly placeholder = input<string>();

  /** Which keyboard phones show. */
  protected readonly inputMode = computed(
    () => ({ digits: 'numeric', decimal: 'decimal' })[this.type() as string] ?? null,
  );
  protected readonly inputType = computed(() => {
    const type = this.type();
    return type === 'code' || type === 'digits' || type === 'decimal' ? 'text' : type;
  });
  /** Everything except ordinary text is written from left to right in every language. */
  protected readonly direction = computed(() => (this.type() === 'text' ? 'auto' : 'ltr'));
}
