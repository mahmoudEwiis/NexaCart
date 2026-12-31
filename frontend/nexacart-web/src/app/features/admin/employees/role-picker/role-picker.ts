import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { SessionService } from '../../../../core/auth/services/session.service';
import { Role } from '../../../../core/employees/employee.models';
import { canGive, roleNameOf } from '../../../../core/employees/permissions';
import { FormField } from '../../../../shared/components/form-field/form-field';

/** Any number of roles. The ones that the user can't give are there too, but can't be changed. */
@Component({
  selector: 'app-role-picker',
  template: `
    <fieldset [attr.aria-describedby]="describedBy()">
      <legend>{{ t(label()) }}</legend>
      <ul>
        @for (role of roles(); track role.id) {
          <li>
            <label>
              <input
                type="checkbox"
                [attr.name]="name()"
                [checked]="control().value.includes(role.id)"
                [disabled]="!canGive(session.user(), role)"
                (change)="toggle(role.id)"
              />
              <bdi>{{ roleNameOf(role.name, t) }}</bdi>
            </label>
          </li>
        }
      </ul>
    </fieldset>
    @if (hint(); as text) {
      <p class="hint" id="{{ name() }}-hint">{{ t(text) }}</p>
    }
    @if (error(); as text) {
      <p class="error" id="{{ name() }}-error">{{ t(text) }}</p>
    }
  `,
  styleUrl: '../../roles/permission-picker/permission-picker.scss',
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
