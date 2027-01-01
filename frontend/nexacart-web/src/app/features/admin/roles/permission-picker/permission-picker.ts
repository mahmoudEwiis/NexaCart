import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Checkbox } from 'primeng/checkbox';
import { Permission } from '../../../../core/auth/models/auth.models';
import { SessionService } from '../../../../core/auth/services/session.service';
import { PERMISSION_GROUPS, togglePermission } from '../../../../core/employees/permissions';
import { FormField } from '../../../../shared/components/form-field/form-field';

/** What a role allows. Permissions that the user doesn't have are there too, but can't be changed. */
@Component({
  selector: 'app-permission-picker',
  imports: [FormsModule, Checkbox],
  templateUrl: './permission-picker.html',
  styleUrl: './permission-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PermissionPicker extends FormField<readonly Permission[]> {
  protected readonly session = inject(SessionService);
  protected readonly groups = PERMISSION_GROUPS;

  readonly readOnly = input(false);

  protected labelOf(permission: Permission): string {
    return this.t(`permission.${permission}`);
  }

  protected toggle(permission: Permission): void {
    this.control().markAsDirty();
    this.control().setValue(togglePermission(this.control().value, permission));
  }
}
