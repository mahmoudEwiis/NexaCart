import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Permission } from '../../../../core/auth/models/auth.models';
import { SessionService } from '../../../../core/auth/services/session.service';
import { PERMISSION_GROUPS, togglePermission } from '../../../../core/employees/permissions';
import { FormField } from '../../../../shared/components/form-field/form-field';

/** What a role allows. Permissions that the user doesn't have are there too, but can't be changed. */
@Component({
  selector: 'app-permission-picker',
  template: `
    <div class="groups">
      @for (group of groups; track group.heading) {
        <fieldset [attr.aria-describedby]="describedBy()">
          <legend>{{ t(group.heading) }}</legend>
          <ul>
            @for (permission of group.permissions; track permission) {
              <li>
                <label>
                  <input
                    type="checkbox"
                    [attr.name]="name()"
                    [value]="permission"
                    [checked]="control().value.includes(permission)"
                    [disabled]="readOnly() || !session.can(permission)"
                    (change)="toggle(permission)"
                  />
                  <span>{{ labelOf(permission) }}</span>
                </label>
              </li>
            }
          </ul>
        </fieldset>
      }
    </div>
    @if (hint(); as text) {
      <p class="hint" id="{{ name() }}-hint">{{ t(text) }}</p>
    }
  `,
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
