import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { Employee, EmployeeSummary, Role } from '../../../../core/employees/employee.models';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { atLeastOne } from '../../../../shared/forms/validators';
import { RolePicker } from '../role-picker/role-picker';

/** Changes what an employee does, from the list. */
@Component({
  selector: 'app-roles-dialog',
  imports: [FormDialog, RolePicker],
  templateUrl: './roles-dialog.html',
  styleUrl: './roles-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RolesDialog {
  private readonly service = inject(EmployeeService);
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required(FormDialog);

  readonly roles = input.required<readonly Role[]>();

  protected readonly employee = signal<EmployeeSummary | null>(null);
  private changed: Employee | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    roleIds: [[] as readonly string[], atLeastOne],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const { roleIds } = this.form.getRawValue();
    this.changed = await firstValueFrom(this.service.setRoles(this.employee()!, roleIds));
    this.dialog().close();
  });

  /** Resolves to what the server answered, or to null when nothing was changed. */
  async open(employee: EmployeeSummary): Promise<Employee | null> {
    this.changed = null;
    this.submission.clear();
    this.form.reset({ roleIds: employee.roles.map(({ id }) => id) });
    this.employee.set(employee);

    await this.dialog().open();
    return this.changed;
  }
}
