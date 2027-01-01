import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { Role } from '../../../../core/employees/employee.models';
import { canGive, roleNameOf, summaryOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../../core/toast/toast.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';
import { tintAt } from '../../people';
import { RowAction, RowMenu } from '../../row-menu/row-menu';
import { WordTags } from '../../word-tags/word-tags';

/** Of the roles that came with the store. */
const ICONS: Partial<Record<string, string>> = {
  SuperAdmin: 'pi-crown',
  StoreManager: 'pi-shop',
  ProductManager: 'pi-box',
  OrderManager: 'pi-receipt',
  InventoryManager: 'pi-warehouse',
};

/** What employees can be. */
@Component({
  selector: 'app-roles',
  imports: [
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    LoadError,
    PageSkeleton,
    RowMenu,
    TableModule,
    WordTags,
  ],
  templateUrl: './roles.html',
  styleUrl: './roles.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Roles {
  private readonly service = inject(RoleService);
  private readonly session = inject(SessionService);
  private readonly toast = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly roleNameOf = roleNameOf;
  protected readonly tintAt = tintAt;
  protected readonly canSeeEmployees = computed(() => this.session.can('users.read'));

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  protected readonly roles = rxResource({ stream: () => this.service.getAll() });
  protected readonly toDelete = signal<Role | null>(null);

  protected iconOf({ name, isBuiltIn }: Role): string {
    return (isBuiltIn && ICONS[name]) || 'pi-users';
  }

  protected allowed(role: Role): readonly string[] {
    if (!role.canChange) {
      return [this.t('roles.everything')];
    }
    const names = summaryOf(role.permissions);
    return (names.length > 0 ? names : ['permission.dashboard.read' as const]).map((name) =>
      this.t(name),
    );
  }

  protected actionsOf(role: Role): readonly RowAction[] {
    const { id, isBuiltIn, canChange, employeeCount } = role;
    return [
      ...(canChange
        ? []
        : [{ label: 'roles.open', icon: 'pi-eye', link: ['/admin/roles', id] } as const]),
      ...(this.canSeeEmployees()
        ? [
            {
              label: 'roles.showEmployees',
              icon: 'pi-users',
              link: ['/admin/users'],
              query: { role: id },
            } as const,
          ]
        : []),
      {
        label: 'roles.duplicate',
        icon: 'pi-clone',
        link: ['/admin/roles/new'],
        query: { from: id },
      },
      ...(!isBuiltIn && employeeCount === 0 && canGive(this.session.user(), role)
        ? [
            {
              label: 'roles.delete',
              icon: 'pi-trash',
              run: () => void this.delete(role),
              danger: true,
            } as const,
          ]
        : []),
    ];
  }

  private async delete(role: Role): Promise<void> {
    this.toDelete.set(role);
    if (!(await this.confirmation().ask())) {
      return;
    }
    try {
      await firstValueFrom(this.service.delete(role.id));
      this.toast.success('form.deleted');
      // The row that had the focus is about to disappear.
      this.heading().nativeElement.focus();
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.roles.reload();
    }
  }

  /** A row that changes keeps its elements, and the focus in them. */
  protected readonly byId = (_: number, { id }: Role): string => id;

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly Role[]): Role[] {
    return items as Role[];
  }
}
