import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Role } from '../../../../core/employees/employee.models';
import { roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';

/** What employees can be. */
@Component({
  selector: 'app-roles',
  imports: [RouterLink, ButtonDirective, LoadError],
  templateUrl: './roles.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    '../../inventory/inventory.scss',
    '../../orders/order-rows/order-rows.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Roles {
  private readonly service = inject(RoleService);
  protected readonly t = inject(I18nService).t;
  protected readonly roleNameOf = roleNameOf;

  protected readonly roles = rxResource({ stream: () => this.service.getAll() });

  protected allowed(role: Role): string {
    // The dashboard is for everybody, so it isn't a choice.
    const count = role.permissions.filter((permission) => permission !== 'dashboard.read').length;
    return role.canChange ? this.t('roles.permissionCount', { count }) : this.t('roles.everything');
  }
}
