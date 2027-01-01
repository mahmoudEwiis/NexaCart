import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Role } from '../../../../core/employees/employee.models';
import { roleNameOf } from '../../../../core/employees/permissions';
import { RoleService } from '../../../../core/employees/role.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

/** What employees can be. */
@Component({
  selector: 'app-roles',
  imports: [RouterLink, ButtonDirective, LoadError, TableModule, PageSkeleton],
  templateUrl: './roles.html',
  styleUrl: './roles.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Roles {
  private readonly service = inject(RoleService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly roleNameOf = roleNameOf;

  protected readonly roles = rxResource({ stream: () => this.service.getAll() });

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly Role[]): Role[] {
    return items as Role[];
  }

  protected allowed(role: Role): string {
    // The dashboard is for everybody, so it isn't a choice.
    const count = role.permissions.filter((permission) => permission !== 'dashboard.read').length;
    return role.canChange ? this.i18n.formatNumber(count) : this.t('roles.everything');
  }
}
