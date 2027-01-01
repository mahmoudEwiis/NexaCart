import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  AdminOrderCounts,
  AdminOrderFilter,
  AdminOrderSummary,
  ORDER_STATUSES,
} from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { PaymentMethod, hasInvoice } from '../../../../core/orders/order.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { DateField } from '../../../../shared/components/date-field/date-field';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { startOf, toPeriod } from '../../../../shared/forms/days';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { CopyService } from '../../copy-button/copy.service';
import { RowAction, RowMenu } from '../../row-menu/row-menu';
import { StatusTab, StatusTabs } from '../../status-tabs/status-tabs';
import { TableFooter } from '../../table-footer/table-footer';
import { ORDER_ACTION_ICONS, OrderAction, OrderDialog } from '../order-dialog/order-dialog';
import { OrderTable } from '../order-table/order-table';

/** The steps that have a button of their own. */
type NextStep = Exclude<OrderAction, 'Cancelled' | 'Returned' | 'Shipment'>;

const PAYMENT_METHODS: readonly PaymentMethod[] = ['CashOnDelivery', 'Online'];

interface Step extends Pick<StatusTab, 'label' | 'hot'> {
  readonly value: string;
  readonly filter: Partial<AdminOrderFilter>;
  readonly counted: keyof AdminOrderCounts;
  /** All of them are paid in cash, so there is no payment method to choose. */
  readonly onlyCash?: boolean;
}

/** What the store has to do, in the order in which it happens. */
const STEPS: readonly Step[] = [
  {
    value: 'ToConfirm',
    label: 'orders.tab.ToConfirm',
    // Payments confirm the orders that are paid online.
    filter: { status: 'Pending', paymentMethod: 'CashOnDelivery' },
    counted: 'toConfirm',
    onlyCash: true,
    hot: true,
  },
  {
    value: 'Confirmed',
    label: 'orders.tab.Confirmed',
    filter: { status: 'Confirmed' },
    counted: 'toPrepare',
  },
  {
    value: 'Processing',
    label: 'orders.tab.Processing',
    filter: { status: 'Processing' },
    counted: 'toShip',
  },
  {
    value: 'Shipped',
    label: 'orders.tab.Shipped',
    filter: { status: 'Shipped' },
    counted: 'onTheWay',
  },
  {
    value: 'CashDue',
    label: 'orders.tab.CashDue',
    filter: { cashDue: true },
    counted: 'cashDue',
    onlyCash: true,
    hot: true,
  },
  {
    value: 'RefundDue',
    label: 'orders.refundDue',
    filter: { refundDue: true },
    counted: 'refundDue',
    hot: true,
  },
];

/** The orders of all customers, or only those that wait for a step. The choices are in the address. */
@Component({
  selector: 'app-admin-orders',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    DateField,
    EmptyState,
    LoadError,
    OrderDialog,
    OrderTable,
    PageSkeleton,
    RowMenu,
    SelectField,
    StatusTabs,
    TableFooter,
    TextField,
  ],
  templateUrl: './orders.html',
  styleUrl: './orders.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminOrders {
  private readonly service = inject(AdminOrderService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly clipboard = inject(CopyService);
  private readonly document = inject(DOCUMENT);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(OrderDialog);

  // From the query of the address, where people can write anything.
  readonly status = input<string>();
  readonly search = input<string>();
  readonly payment = input<string>();
  readonly from = input<string>();
  readonly to = input<string>();
  readonly page = input<string>();

  protected readonly step = computed(
    () => STEPS.find(({ value }) => value === this.status()) ?? null,
  );
  /** A status without a step, which the links of the dashboard ask for. */
  private readonly otherStatus = computed(() =>
    this.step() ? null : (ORDER_STATUSES.find((status) => status === this.status()) ?? null),
  );
  protected readonly shownTab = computed(() => this.step()?.value ?? this.otherStatus());

  private readonly filter = computed(() => ({
    search: this.search(),
    paymentMethod: this.step()?.onlyCash
      ? undefined
      : PAYMENT_METHODS.find((method) => method === this.payment()),
    ...toPeriod(this.from(), this.to()),
  }));
  /** Besides the tab. */
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));
  private readonly query = computed(() => {
    const { from, to, ...filter } = this.filter();
    return {
      ...filter,
      fromDate: from && startOf(from),
      // The whole last day counts.
      toDate: to && startOf(to, 1),
    };
  });
  private readonly pageNumber = computed(() => Math.max(1, Math.trunc(Number(this.page())) || 1));

  protected readonly form = inject(NonNullableFormBuilder).group({
    search: '',
    payment: '',
    from: '',
    to: '',
  });
  protected readonly paymentOptions = computed(() => [
    { value: '', label: this.t('orders.anyPayment') },
    ...PAYMENT_METHODS.map((method) => ({
      value: method as string,
      label: this.t(`order.payment.${method}`),
    })),
  ]);

  protected readonly orders = rxResource({
    params: (): AdminOrderFilter => ({
      ...this.query(),
      ...(this.step()?.filter ?? { status: this.otherStatus() ?? undefined }),
      page: this.pageNumber(),
    }),
    stream: ({ params }) => this.service.find(params),
  });
  private readonly counts = rxResource({
    params: () => this.query(),
    stream: ({ params }) => this.service.count(params),
  });
  protected readonly tabs = computed((): StatusTab[] => {
    // The tabs also work without the numbers.
    const counts = this.counts.hasValue() ? this.counts.value() : null;
    const other = this.otherStatus();
    return [
      { value: null, label: 'list.all', count: null },
      ...STEPS.map(({ value, label, hot, counted }) => ({
        value,
        label,
        hot,
        count: counts && counts[counted],
      })),
      ...(other ? [{ value: other, label: `order.status.${other}`, count: null } as const] : []),
    ];
  });

  /** What the page says when there are no orders. */
  protected readonly emptyText = computed(() => {
    if (this.filtered()) {
      return 'orders.noMatches';
    }
    switch (this.shownTab()) {
      case null:
        return 'orders.none';
      case 'CashDue':
        return 'orders.noCashDue';
      case 'RefundDue':
        return 'orders.noRefundDue';
      default:
        return 'orders.noneHere';
    }
  });

  private readonly canChange = computed(() => this.session.can('orders.update-status'));
  private readonly canSeeCustomer = computed(() => this.session.can('customers.read'));

  constructor() {
    effect(() => {
      const { search = '', from = '', to = '' } = this.filter();
      // Also where it can't be chosen, so it is still there in the next tab.
      const payment = PAYMENT_METHODS.find((method) => method === this.payment()) ?? '';
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, payment, from, to }, { emitEvent: false });
    });
    this.form.controls.payment.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.apply());
  }

  protected apply(): void {
    const { search, payment, from, to } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: {
        status: this.shownTab(),
        search: search.trim() || null,
        payment: payment || null,
        from: from || null,
        to: to || null,
      },
    });
  }

  /** What usually happens next. */
  protected nextOf({ nextStatuses, canCollectPayment }: AdminOrderSummary): NextStep | null {
    if (!this.canChange()) {
      return null;
    }
    if (canCollectPayment) {
      return 'Cash';
    }
    for (const status of nextStatuses) {
      if (status !== 'Pending' && status !== 'Cancelled' && status !== 'Returned') {
        return status;
      }
    }
    return null;
  }

  protected nextKey(step: NextStep) {
    return `orders.next.${step}` as const;
  }

  protected iconOf(action: OrderAction): string {
    return ORDER_ACTION_ICONS[action];
  }

  protected waitsForCustomer({ status, paymentMethod }: AdminOrderSummary): boolean {
    return status === 'Pending' && paymentMethod === 'Online';
  }

  protected actionsOf(order: AdminOrderSummary): readonly RowAction[] {
    const page = ['/admin/orders', order.id];
    return [
      { label: 'orders.open', icon: 'pi-eye', link: page },
      {
        label: 'orders.copyPhone',
        icon: 'pi-copy',
        run: () => void this.clipboard.copy(localPhoneNumber(order.phoneNumber)),
      },
      ...(hasInvoice(order)
        ? [{ label: 'invoice.title', icon: 'pi-print', link: [...page, 'invoice'] } as const]
        : []),
      ...(this.canSeeCustomer()
        ? [
            {
              label: 'orders.ofCustomer',
              icon: 'pi-user',
              link: ['/admin/customers', order.customerId],
            } as const,
          ]
        : []),
      ...(this.canChange() && order.status === 'Shipped' ? [this.toAction('Shipment', order)] : []),
      ...(this.canChange()
        ? (['Cancelled', 'Returned'] as const)
            .filter((status) => order.nextStatuses.includes(status))
            .map((status) => this.toAction(status, order, true))
        : []),
    ];
  }

  private toAction(action: OrderAction, order: AdminOrderSummary, danger = false): RowAction {
    return {
      label: `orders.do.${action}`,
      icon: ORDER_ACTION_ICONS[action],
      run: () => void this.run(action, order),
      danger,
    };
  }

  /** Asks first, because the customer is told about it and it can't be taken back. */
  protected async run(action: OrderAction, order: AdminOrderSummary): Promise<void> {
    const changed = await this.dialog().open(action, order);
    if (changed) {
      this.toast.success('orders.changed', { number: order.number });
      // It goes to the next tab, but stays in the list of all orders.
      const stays = action === 'Shipment' || this.shownTab() === null;
      const next = stays
        ? this.document.getElementById(`order-${order.id}`)
        : this.heading().nativeElement;
      // The button that was pressed may be gone. The page stays where it is, for the next order.
      next?.focus({ preventScroll: true });

      if (!stays && this.pageNumber() > 1 && this.orders.value()?.items.length === 1) {
        // This page is empty now.
        void this.router.navigate([], {
          queryParams: { page: this.pageNumber() - 1 },
          queryParamsHandling: 'merge',
        });
      }
    }
    // Without a change too: it may have been refused because somebody else was faster.
    this.orders.reload();
    this.counts.reload();
  }
}
