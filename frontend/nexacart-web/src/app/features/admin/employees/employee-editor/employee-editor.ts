import { ChangeDetectionStrategy, Component, inject, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom } from 'rxjs';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService, Language } from '../../../../core/i18n/services/i18n.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { CanLeave } from '../../../../shared/forms/unsaved-changes.guard';
import { atLeastOne, email, notEmpty, phoneNumber } from '../../../../shared/forms/validators';
import { RolePicker } from '../role-picker/role-picker';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** Adds an employee, who chooses the password with an emailed link. */
@Component({
  selector: 'app-employee-editor',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    LoadError,
    Message,
    RolePicker,
    SelectField,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './employee-editor.html',
  styleUrl: './employee-editor.scss',
  host: { '(window:beforeunload)': 'warnBeforeClosing($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeEditor implements CanLeave {
  private readonly service = inject(EmployeeService);
  private readonly roleService = inject(RoleService);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly confirmation = viewChild.required(ConfirmDialog);

  protected readonly roles = rxResource({ stream: () => this.roleService.getAll() });
  protected readonly languages = [
    { value: 'en', label: 'English' },
    { value: 'ar', label: 'العربية' },
  ];

  protected readonly form = inject(NonNullableFormBuilder).group({
    fullName: ['', notEmpty],
    email: ['', [notEmpty, email]],
    phoneNumber: ['', [notEmpty, phoneNumber]],
    language: [this.i18n.language() as string],
    roleIds: [[] as readonly number[], atLeastOne],
  });

  protected readonly submission = formSubmission(
    this.form,
    async () => {
      const { language, ...values } = this.form.getRawValue();
      const { employee } = await firstValueFrom(
        this.service.invite({ ...values, language: language as Language }),
      );
      this.form.markAsPristine();
      await this.router.navigate(['/admin/users', employee.id]);
    },
    'employees.resent',
  );

  canLeave(): boolean | Promise<boolean> {
    return !this.form.dirty || this.confirmation().ask();
  }

  protected warnBeforeClosing(event: BeforeUnloadEvent): void {
    if (this.form.dirty) {
      event.preventDefault();
    }
  }
}
