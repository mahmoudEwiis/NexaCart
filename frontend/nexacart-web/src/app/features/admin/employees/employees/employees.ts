import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { isUuid } from '../../../../core/api/is-uuid';
import { SessionService } from '../../../../core/auth/services/session.service';
import {
  Employee,
  EmployeeStatus,
  EmployeeSummary,
} from '../../../../core/employees/employee.models';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { DeactivateDialog } from '../../deactivate-dialog/deactivate-dialog';
import { letterOf, tintOf } from '../../people';
import { RowAction, RowMenu } from '../../row-menu/row-menu';
import { StatusTab, StatusTabs } from '../../status-tabs/status-tabs';
import { TableFooter } from '../../table-footer/table-footer';
import { WordTags } from '../../word-tags/word-tags';
import { statusOf } from '../employee-status';
import { RolesDialog } from '../roles-dialog/roles-dialog';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** What the address says for each status. */
const STATUSES = {
  active: 'Active',
  invited: 'Invited',
  inactive: 'Inactive',
} as const satisfies Record<string, EmployeeStatus>;
type Status = keyof typeof STATUSES;
const STATUS_NAMES = Object.keys(STATUSES) as Status[];

/** The button that is in the row itself. */
const NEXT = {
  activate: { label: 'employees.activate', icon: 'pi-check-circle' },
  resend: { label: 'employees.resendShort', icon: 'pi-send' },
  roles: { label: 'employees.changeRoles', icon: 'pi-id-card' },
} as const;

/** Everybody who works in the store. The choices are in the address. */
@Component({
  selector: 'app-employees',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    DeactivateDialog,
    EmptyState,
    LoadError,
    RolesDialog,
    RowMenu,
    SelectField,
    StatusTabs,
    TableFooter,
    TableModule,
    Tag,
    TextField,
    PageSkeleton,
    WordTags,
  ],
  templateUrl: './employees.html',
  styleUrl: './employees.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Employees {
  private readonly service = inject(EmployeeService);
  private readonly roleService = inject(RoleService);
  private readonly router = inject(Router);
  private readonly session = inject(SessionService);
  private readonly toast = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly letterOf = letterOf;
  protected readonly tintOf = tintOf;
  protected readonly statusOf = statusOf;
  protected readonly canInvite = computed(() => this.session.can('users.manage'));
  private readonly canSeeActivity = computed(() => this.session.can('audit.read'));

  private readonly rolesDialog = viewChild.required(RolesDialog);
  private readonly deactivateDialog = viewChild.required(DeactivateDialog);

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly role = input<string>();
  readonly status = input<string>();
  readonly page = input<string>();

  protected readonly shownStatus = computed(
    () => STATUS_NAMES.find((status) => status === this.status()) ?? null,
  );
  private readonly filter = computed(() => ({
    search: this.search(),
    roleId: [this.role() ?? ''].find(isUuid),
  }));
  /** Besides the tab. */
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '', role: '' });
  private readonly roleList = rxResource({ stream: () => this.roleService.getAll() });
  /** Without them, the page still works. */
  protected readonly roles = computed(() =>
    this.roleList.hasValue() ? this.roleList.value() : [],
  );
  protected readonly roleOptions = computed(() => [
    { value: '', label: this.t('employees.anyRole') },
    ...this.roles().map(({ id, name }) => ({ value: id, label: roleNameOf(name, this.t) })),
  ]);

  protected readonly employees = rxResource({
    params: () => {
      const status = this.shownStatus();
      return {
        ...this.filter(),
        status: status === null ? undefined : STATUSES[status],
        page: Math.max(1, Math.trunc(Number(this.page())) || 1),
      };
    },
    stream: ({ params }) => this.service.find(params),
  });
  private readonly counts = rxResource({
    params: () => this.filter(),
    stream: ({ params }) => this.service.count(params),
  });
  protected readonly tabs = computed((): StatusTab[] => {
    // The tabs also work without the numbers.
    const counts = this.counts.hasValue() ? this.counts.value() : null;
    return [
      {
        value: null,
        label: 'list.all',
        count: counts && counts.active + counts.invited + counts.inactive,
      },
      { value: 'active', label: 'customers.active', count: counts && counts.active },
      { value: 'invited', label: 'employees.invited', count: counts && counts.invited, hot: true },
      { value: 'inactive', label: 'customers.inactive', count: counts && counts.inactive },
    ];
  });

  /** The id of the employee who is being changed. */
  protected readonly busy = signal<string | null>(null);

  constructor() {
    effect(() => {
      const { search = '', roleId = '' } = this.filter();
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, role: roleId }, { emitEvent: false });
    });
    this.form.controls.role.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
  }

  protected apply(): void {
    const { search, role } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search: search.trim() || null, role: role || null, page: null },
      queryParamsHandling: 'merge',
    });
  }

  protected isMe({ id }: EmployeeSummary): boolean {
    return this.session.user()?.id === id;
  }

  protected seenAt(employee: EmployeeSummary): string {
    if (this.isMe(employee)) {
      return this.i18n.formatAgo(new Date().toISOString());
    }
    return employee.lastSeenAt
      ? this.i18n.formatAgo(employee.lastSeenAt)
      : this.t('employees.neverSeen');
  }

  protected nextOf({ canManage, isActive, isInvited }: EmployeeSummary) {
    if (!canManage) {
      return null;
    }
    if (!isActive) {
      return NEXT.activate;
    }
    if (isInvited) {
      return NEXT.resend;
    }
    return this.roles().length > 0 ? NEXT.roles : null;
  }

  protected run(next: ReturnType<Employees['nextOf']>, employee: EmployeeSummary): Promise<void> {
    switch (next) {
      case NEXT.activate:
        return this.change(employee, async () => {
          this.show(await firstValueFrom(this.service.activate(employee.id)));
          this.toast.success('customers.activated', { name: employee.fullName });
        });
      case NEXT.resend:
        return this.change(employee, async () => {
          await firstValueFrom(this.service.resendInvitation(employee.id));
          this.toast.success('employees.invitedAgain', { name: employee.fullName });
        });
      default:
        return this.changeRoles(employee);
    }
  }

  protected actionsOf(employee: EmployeeSummary): readonly RowAction[] {
    const { id, canManage, isActive, isInvited } = employee;
    return [
      { label: 'employees.open', icon: 'pi-eye', link: ['/admin/users', id] },
      // For the others it is the button in the row.
      ...(canManage && (isInvited || !isActive) && this.roles().length > 0
        ? [
            {
              label: NEXT.roles.label,
              icon: NEXT.roles.icon,
              run: () => void this.changeRoles(employee),
            },
          ]
        : []),
      ...(this.canSeeActivity()
        ? [
            {
              label: 'employees.activity',
              icon: 'pi-history',
              link: ['/admin/users', id, 'activity'],
            } as const,
          ]
        : []),
      ...(canManage && isActive
        ? [
            {
              label: 'customers.deactivate',
              icon: 'pi-ban',
              run: () => void this.deactivate(employee),
              danger: true,
            } as const,
          ]
        : []),
    ];
  }

  private async changeRoles(employee: EmployeeSummary): Promise<void> {
    const changed = await this.rolesDialog().open(employee);
    if (changed) {
      this.show(changed);
      this.toast.success('employees.rolesChanged', { name: employee.fullName });
    } else {
      // It may have been refused because somebody else changed them.
      this.reload();
    }
  }

  private async deactivate(employee: EmployeeSummary): Promise<void> {
    const changed = await this.deactivateDialog().open(employee.fullName, (reason) =>
      this.service.deactivate(employee.id, reason),
    );
    if (changed) {
      this.show(changed);
      this.toast.success('customers.deactivated', { name: employee.fullName });
    }
  }

  private async change({ id }: EmployeeSummary, work: () => Promise<void>): Promise<void> {
    if (this.busy() !== null) {
      return;
    }
    this.busy.set(id);
    try {
      await work();
    } catch (failure) {
      this.toast.error(errorKey(failure));
      this.reload();
    } finally {
      this.busy.set(null);
    }
  }

  private show({ employee }: Employee): void {
    // The row stays where it is, even when the list is only of the others, so a mistake is easy to see.
    this.employees.update(
      (list) =>
        list && {
          ...list,
          items: list.items.map((item) => (item.id === employee.id ? employee : item)),
        },
    );
    this.counts.reload();
  }

  private reload(): void {
    this.employees.reload();
    this.counts.reload();
  }

  protected rolesOf({ roles }: EmployeeSummary): readonly string[] {
    return roles.map(({ name }) => roleNameOf(name, this.t));
  }

  /** A row that changes keeps its elements, and the focus in them. */
  protected readonly byId = (_: number, { id }: EmployeeSummary): string => id;

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly EmployeeSummary[]): EmployeeSummary[] {
    return items as EmployeeSummary[];
  }
}
