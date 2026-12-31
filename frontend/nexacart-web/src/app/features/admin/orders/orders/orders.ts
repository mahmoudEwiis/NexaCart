import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ORDER_STATUSES } from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { OrderStatusBadge } from '../../../../shared/components/order-status/order-status';
import { Pager } from '../../../../shared/components/pager/pager';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { startOf, toPeriod } from '../../../../shared/forms/days';

/** The orders of all customers, or only those whose cash is still due. The choices are in the address. */
@Component({
  selector: 'app-admin-orders',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    LoadError,
    OrderStatusBadge,
    Pager,
    SelectField,
    TextField,
  ],
  templateUrl: './orders.html',
  styleUrls: [
    '../../../../shared/styles/page.scss',
    '../../catalog/catalog-list.scss',
    '../../inventory/inventory.scss',
    './orders.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminOrders {
  private readonly service = inject(AdminOrderService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  // From the query of the address, where people can write anything.
  readonly view = input<string>();
  readonly search = input<string>();
  readonly status = input<string>();
  readonly from = input<string>();
  readonly to = input<string>();
  readonly page = input<string>();

  protected readonly cashDue = computed(() => this.view() === 'cash');
  private readonly filter = computed(() => ({
    search: this.search(),
    // Only delivered orders have cash to collect.
    status: this.cashDue() ? undefined : ORDER_STATUSES.find((status) => status === this.status()),
    ...toPeriod(this.from(), this.to()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({
    search: '',
    status: '',
    from: '',
    to: '',
  });
  protected readonly statusOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...ORDER_STATUSES.map((status) => ({
      value: status as string,
      label: this.t(`order.status.${status}`),
    })),
  ]);

  protected readonly orders = rxResource({
    params: () => ({
      ...this.filter(),
      cashDue: this.cashDue(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params: { from, to, cashDue, ...filter } }) =>
      this.service.find({
        ...filter,
        cashDue: cashDue || undefined,
        fromDate: from && startOf(from),
        // The whole last day counts.
        toDate: to && startOf(to, 1),
      }),
  });

  constructor() {
    effect(() => {
      const { search = '', status = '', from = '', to = '' } = this.filter();
      this.form.setValue({ search, status, from, to });
    });
  }

  protected apply(): void {
    const { search, status, from, to } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: {
        view: this.cashDue() ? 'cash' : null,
        search: search.trim() || null,
        status: status || null,
        from: from || null,
        to: to || null,
      },
    });
  }
}
