import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { merge } from 'rxjs';
import { isUuid } from '../../../../core/api/is-uuid';
import { SessionService } from '../../../../core/auth/services/session.service';
import { EmployeeSummary } from '../../../../core/employees/employee.models';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { TableFooter } from '../../table-footer/table-footer';
import { statusOf } from '../employee-status';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

const STATUSES = ['active', 'inactive'] as const;

/** Everybody who works in the store. The choices are in the address. */
@Component({
  selector: 'app-employees',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    LoadError,
    SelectField,
    TableFooter,
    TableModule,
    Tag,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './employees.html',
  styleUrl: './employees.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Employees {
  private readonly service = inject(EmployeeService);
  private readonly roleService = inject(RoleService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly localPhoneNumber = localPhoneNumber;
  protected readonly statusOf = statusOf;
  protected readonly canManage = inject(SessionService).can('users.manage');

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly role = input<string>();
  readonly status = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    roleId: [this.role() ?? ''].find(isUuid),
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
      value: id,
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
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, role: roleId, status }, { emitEvent: false });
    });
    merge(this.form.controls.role.valueChanges, this.form.controls.status.valueChanges)
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.apply());
  }

  protected rolesOf(employee: EmployeeSummary): string {
    return this.i18n.formatList(employee.roles.map(({ name }) => roleNameOf(name, this.t)));
  }

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly EmployeeSummary[]): EmployeeSummary[] {
    return items as EmployeeSummary[];
  }

  protected apply(): void {
    const { search, role, status } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search: search.trim() || null, role: role || null, status: status || null },
    });
  }
}
