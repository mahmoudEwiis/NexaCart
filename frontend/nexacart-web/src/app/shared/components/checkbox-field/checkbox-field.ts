import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Checkbox } from 'primeng/checkbox';
import { FormField } from '../form-field/form-field';

/** Something that is on or off. */
@Component({
  selector: 'app-checkbox-field',
  imports: [ReactiveFormsModule, Checkbox],
  templateUrl: './checkbox-field.html',
  styleUrl: './checkbox-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CheckboxField extends FormField<boolean> {
  /** PrimeNG has no input for this. */
  protected readonly attributes = computed(() => ({
    input: { 'aria-describedby': this.describedBy() },
  }));
}
