import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Timeline } from 'primeng/timeline';
import { AuditService } from '../../../../core/audit/audit.service';
import { SessionService } from '../../../../core/auth/services/session.service';
import { EmployeeService } from '../../../../core/employees/employee.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';
import { dayOf } from '../../../../shared/forms/days';
import { dayName, shortDay, timeOf } from '../../catalog/stock-movements/moments';
import { TableFooter } from '../../table-footer/table-footer';
import { describeEntry } from './describe-entry';

/** The sensitive things that one employee did, the newest first. */
@Component({
  selector: 'app-employee-activity',
  imports: [RouterLink, EmptyState, LoadError, PageSkeleton, TableFooter, Timeline],
  templateUrl: './employee-activity.html',
  styleUrl: './employee-activity.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeActivity {
  private readonly audit = inject(AuditService);
  private readonly employeeService = inject(EmployeeService);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** From the route. */
  readonly id = input.required<string>();
  /** From the query of the address, where people can write anything. */
  readonly page = input<string>();

  protected readonly employee = rxResource({
    params: () => this.id(),
    stream: ({ params }) => this.employeeService.get(params),
  });
  protected readonly entries = rxResource({
    params: () => ({
      userId: this.id(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params }) => this.audit.find(params),
  });
  protected readonly rows = computed(() => {
    const locale = this.i18n.locale();
    const entries = this.entries.hasValue() ? this.entries.value().items : [];
    return entries.map((entry, index) => ({
      ...describeEntry(entry, this.i18n, (permission) => this.session.can(permission)),
      createdAt: entry.createdAt,
      day: shortDay(entry.createdAt, locale),
      dayName: dayName(entry.createdAt, locale),
      time: timeOf(entry.createdAt, locale),
      startsDay: index === 0 || dayOf(entry.createdAt) !== dayOf(entries[index - 1].createdAt),
    }));
  });

  /** PrimeNG draws plain boxes, which screen readers would not count. */
  protected readonly attributes = { event: { role: 'listitem' } };
}
