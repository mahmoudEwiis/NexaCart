import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonDirective, ButtonIcon, ButtonLabel } from 'primeng/button';
import { Message } from 'primeng/message';
import { Tag } from 'primeng/tag';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { Employee, EmployeeSummary } from '../../../../core/employees/employee.models';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { PERMISSION_GROUPS, roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { atLeastOne, localPhoneNumber } from '../../../../shared/forms/validators';
import { DeactivateDialog } from '../../deactivate-dialog/deactivate-dialog';
import { statusOf } from '../employee-status';
import { RolePicker } from '../role-picker/role-picker';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** One employee, with the roles and whether the account may be used. */
@Component({
  selector: 'app-employee-details',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    ButtonIcon,
    ButtonLabel,
    DeactivateDialog,
    LoadError,
    Message,
    RolePicker,
    Tag,
    PageSkeleton,
  ],
  templateUrl: './employee-details.html',
  styleUrl: './employee-details.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeDetails {
  private readonly toast = inject(ToastService);
  private readonly service = inject(EmployeeService);
  private readonly roleService = inject(RoleService);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly localPhoneNumber = localPhoneNumber;
  protected readonly roleNameOf = roleNameOf;
  protected readonly statusOf = statusOf;

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(DeactivateDialog);

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly details = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.service.get(params),
  });
  protected readonly roles = rxResource({ stream: () => this.roleService.getAll() });
  protected readonly canSeeActivity = computed(() => this.session.can('audit.read'));
  protected readonly isMe = computed(() => this.session.user()?.id === this.id());
  /** What the roles allow, in the order of the menu. */
  protected readonly allowed = computed(() => {
    const permissions = this.details.hasValue() ? this.details.value().permissions : [];
    return PERMISSION_GROUPS.map((group) => ({
      heading: group.heading,
      labels: group.permissions
        .filter((permission) => permissions.includes(permission))
        .map((permission) => this.t(`permission.${permission}`)),
    })).filter(({ labels }) => labels.length > 0);
  });

  protected readonly form = inject(NonNullableFormBuilder).group({
    roleIds: [[] as readonly string[], atLeastOne],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const { roleIds } = this.form.getRawValue();
    this.show(await firstValueFrom(this.service.setRoles(this.details.value()!.employee, roleIds)));
  });

  protected readonly busy = signal(false);

  constructor() {
    effect(() => {
      if (this.details.hasValue()) {
        this.form.reset({ roleIds: this.details.value().employee.roles.map(({ id }) => id) });
      }
    });
  }

  protected activate(employee: EmployeeSummary): Promise<void> {
    return this.run(async () =>
      this.show(await firstValueFrom(this.service.activate(employee.id))),
    );
  }

  protected resend(employee: EmployeeSummary): Promise<void> {
    return this.run(async () => {
      await firstValueFrom(this.service.resendInvitation(employee.id));
      this.toast.success('employees.resent');
    });
  }

  protected async deactivate(employee: EmployeeSummary): Promise<void> {
    const changed = await this.dialog().open(employee.fullName, (reason) =>
      this.service.deactivate(employee.id, reason),
    );
    if (changed) {
      this.show(changed);
    }
  }

  private async run(work: () => Promise<void>): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    try {
      await work();
    } catch (failure) {
      this.toast.error(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
  }

  private show(changed: Employee): void {
    this.details.set(changed);
    this.toast.success('orders.saved');
    // The button that was pressed may be gone.
    this.heading()?.nativeElement.focus();
  }
}
