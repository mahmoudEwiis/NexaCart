import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ORDER_STATUSES } from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { DateField } from '../../../../shared/components/date-field/date-field';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { startOf, toPeriod } from '../../../../shared/forms/days';
import { OrderTable } from '../order-table/order-table';
import { TableFooter } from '../../table-footer/table-footer';

/** The lists in which something is still to do with the money. */
const VIEWS = ['cash', 'refund'] as const;

/** The orders of all customers, or only those of a view. The choices are in the address. */
@Component({
  selector: 'app-admin-orders',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    DateField,
    EmptyState,
    ListSkeleton,
    LoadError,
    OrderTable,
    SelectField,
    TableFooter,
    TextField,
  ],
  templateUrl: './orders.html',
  styleUrl: './orders.scss',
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

  protected readonly shownView = computed(() => VIEWS.find((view) => view === this.view()) ?? null);
  private readonly filter = computed(() => ({
    search: this.search(),
    // Only delivered orders have cash to collect.
    status:
      this.shownView() === 'cash'
        ? undefined
        : ORDER_STATUSES.find((status) => status === this.status()),
    ...toPeriod(this.from(), this.to()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({
    search: '',
    status: '',
    from: '',
    to: '',
  });
  protected readonly views = [
    { view: null, label: 'orders.all' },
    { view: 'cash', label: 'orders.cashDue' },
    { view: 'refund', label: 'orders.refundDue' },
  ] as const;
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
      view: this.shownView(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params: { from, to, view, ...filter } }) =>
      this.service.find({
        ...filter,
        cashDue: view === 'cash' || undefined,
        refundDue: view === 'refund' || undefined,
        fromDate: from && startOf(from),
        // The whole last day counts.
        toDate: to && startOf(to, 1),
      }),
  });

  /** What the page says when there are no orders. */
  protected readonly emptyText = computed(() => {
    if (this.filtered()) {
      return 'orders.noMatches';
    }
    const view = this.shownView();
    return view
      ? ({ cash: 'orders.noCashDue', refund: 'orders.noRefundDue' } as const)[view]
      : 'orders.none';
  });

  constructor() {
    effect(() => {
      const { search = '', status = '', from = '', to = '' } = this.filter();
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, status, from, to }, { emitEvent: false });
    });
    this.form.controls.status.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
  }

  protected apply(): void {
    const { search, status, from, to } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: {
        view: this.shownView(),
        search: search.trim() || null,
        status: status || null,
        from: from || null,
        to: to || null,
      },
    });
  }
}
