import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { SessionService } from '../../../../core/auth/services/session.service';
import { EmployeeSummary } from '../../../../core/employees/employee.models';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { Pager } from '../../../../shared/components/pager/pager';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';

const STATUSES = ['active', 'inactive'] as const;

/** Everybody who works in the store. The choices are in the address. */
@Component({
  selector: 'app-employees',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    LoadError,
    Pager,
    SelectField,
    TextField,
  ],
  templateUrl: './employees.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    '../../inventory/inventory.scss',
    '../../orders/order-rows/order-rows.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Employees {
  private readonly service = inject(EmployeeService);
  private readonly roleService = inject(RoleService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly canManage = inject(SessionService).can('users.manage');

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly role = input<string>();
  readonly status = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    roleId: Math.trunc(Number(this.role())) || undefined,
    status: STATUSES.find((status) => status === this.status()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({
    search: '',
    role: '',
    status: '',
  });
  private readonly roles = rxResource({ stream: () => this.roleService.getAll() });
  protected readonly roleOptions = computed(() => [
    { value: '', label: this.t('employees.anyRole') },
    // Without the list, the page still works.
    ...(this.roles.hasValue() ? this.roles.value() : []).map(({ id, name }) => ({
      value: String(id),
      label: roleNameOf(name, this.t),
    })),
  ]);
  protected readonly statusOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...STATUSES.map((status) => ({
      value: status as string,
      label: this.t(`customers.${status}`),
    })),
  ]);

  protected readonly employees = rxResource({
    params: () => ({
      ...this.filter(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params: { status, ...filter } }) =>
      this.service.find({ ...filter, isActive: status && status === 'active' }),
  });

  constructor() {
    effect(() => {
      const { search = '', roleId = '', status = '' } = this.filter();
      this.form.setValue({ search, role: String(roleId), status });
    });
  }

  protected rolesOf(employee: EmployeeSummary): string {
    return this.i18n.formatList(employee.roles.map(({ name }) => roleNameOf(name, this.t)));
  }

  protected apply(): void {
    const { search, role, status } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search: search.trim() || null, role: role || null, status: status || null },
    });
  }
}
