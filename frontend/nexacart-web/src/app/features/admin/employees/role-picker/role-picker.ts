import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Checkbox } from 'primeng/checkbox';
import { SessionService } from '../../../../core/auth/services/session.service';
import { Role } from '../../../../core/employees/employee.models';
import { canGive, roleNameOf } from '../../../../core/employees/permissions';
import { FormField } from '../../../../shared/components/form-field/form-field';

/** Any number of roles. The ones that the user can't give are there too, but can't be changed. */
@Component({
  selector: 'app-role-picker',
  imports: [FormsModule, Checkbox],
  templateUrl: './role-picker.html',
  styleUrl: './role-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RolePicker extends FormField<readonly string[]> {
  protected readonly session = inject(SessionService);
  protected readonly canGive = canGive;
  protected readonly roleNameOf = roleNameOf;

  readonly roles = input.required<readonly Role[]>();

  /** What the control says. In a dialog it changes while the page stays as it is. */
  protected readonly chosen = signal<readonly string[]>([]);

  constructor() {
    super();
    effect((onCleanup) => {
      const control = this.control();
      untracked(() => this.chosen.set(control.value));
      const subscription = control.valueChanges.subscribe((value) => this.chosen.set(value));
      onCleanup(() => subscription.unsubscribe());
    });
  }

  protected toggle(id: string): void {
    const chosen = this.control().value;
    this.control().markAsDirty();
    this.control().markAsTouched();
    this.control().setValue(
      chosen.includes(id) ? chosen.filter((other) => other !== id) : [...chosen, id],
    );
  }
}
