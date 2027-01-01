import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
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
export class RolePicker extends FormField<readonly number[]> {
  protected readonly session = inject(SessionService);
  protected readonly canGive = canGive;
  protected readonly roleNameOf = roleNameOf;

  readonly roles = input.required<readonly Role[]>();

  protected toggle(id: number): void {
    const chosen = this.control().value;
    this.control().markAsDirty();
    this.control().markAsTouched();
    this.control().setValue(
      chosen.includes(id) ? chosen.filter((other) => other !== id) : [...chosen, id],
    );
  }
}
