import { ChangeDetectionStrategy, Component, computed } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { ToggleSwitch } from 'primeng/toggleswitch';
import { FormField } from '../form-field/form-field';

/** A setting that is on or off. To agree to something, or to choose from a list, use a checkbox. */
@Component({
  selector: 'app-switch-field',
  imports: [ReactiveFormsModule, ToggleSwitch],
  templateUrl: './switch-field.html',
  styleUrl: './switch-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SwitchField extends FormField<boolean> {
  /** PrimeNG has no input for this. */
  protected readonly attributes = computed(() => ({
    input: { 'aria-describedby': this.describedBy() },
  }));
}
