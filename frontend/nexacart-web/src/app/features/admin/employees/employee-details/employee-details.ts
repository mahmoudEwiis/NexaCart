import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { Employee, EmployeeSummary } from '../../../../core/employees/employee.models';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { PERMISSION_GROUPS, roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { TranslationKey } from '../../../../core/i18n/models/translation.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { atLeastOne, localPhoneNumber } from '../../../../shared/forms/validators';
import { DeactivateDialog } from '../../deactivate-dialog/deactivate-dialog';
import { RolePicker } from '../role-picker/role-picker';

/** One employee, with the roles and whether the account may be used. */
@Component({
  selector: 'app-employee-details',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    DeactivateDialog,
    LoadError,
    RolePicker,
  ],
  templateUrl: './employee-details.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../../../shared/styles/order.scss',
    '../../customers/customer-details/customer-details.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeDetails {
  private readonly service = inject(EmployeeService);
  private readonly roleService = inject(RoleService);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly localPhoneNumber = localPhoneNumber;
  protected readonly roleNameOf = roleNameOf;

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(DeactivateDialog);

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly details = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.service.get(params),
  });
  protected readonly roles = rxResource({ stream: () => this.roleService.getAll() });
  protected readonly isMe = computed(() => this.session.user()?.id === Number(this.id()));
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
    roleIds: [[] as readonly number[], atLeastOne],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    this.clear();
    const { roleIds } = this.form.getRawValue();
    this.show(await firstValueFrom(this.service.setRoles(Number(this.id()), roleIds)));
  });

  protected readonly busy = signal(false);
  /** What was just done here. */
  protected readonly done = linkedSignal<string, TranslationKey | null>({
    source: this.id,
    computation: () => null,
  });
  protected readonly error = linkedSignal<string, TranslationKey | null>({
    source: this.id,
    computation: () => null,
  });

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
      this.done.set('employees.resent');
    });
  }

  protected async deactivate(employee: EmployeeSummary): Promise<void> {
    this.clear();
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
    this.clear();
    this.busy.set(true);
    try {
      await work();
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
  }

  private clear(): void {
    this.done.set(null);
    this.error.set(null);
  }

  private show(changed: Employee): void {
    this.details.set(changed);
    this.done.set('orders.saved');
    // The button that was pressed may be gone.
    this.heading()?.nativeElement.focus();
  }
}
