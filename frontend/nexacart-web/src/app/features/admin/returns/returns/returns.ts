import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { firstValueFrom } from 'rxjs';
import { errorKey } from '../../../../core/api/models/api-error';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { refundablePayment } from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { AdminReturnService } from '../../../../core/orders/admin-return.service';
import {
  AdminReturn,
  AdminReturnCounts,
  AdminReturnFilter,
  RETURN_STATUSES,
} from '../../../../core/orders/return.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';
import { ReturnStatusBadge } from '../../../../shared/components/return-status/return-status';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { CopyService } from '../../copy-button/copy.service';
import { RefundDialog } from '../../orders/refund-dialog/refund-dialog';
import { RowAction, RowMenu } from '../../row-menu/row-menu';
import { StatusTab, StatusTabs } from '../../status-tabs/status-tabs';
import { TableFooter } from '../../table-footer/table-footer';
import {
  RETURN_ACTIONS,
  RETURN_ACTION_ICONS,
  ReturnAction,
  ReturnDialog,
} from '../return-dialog/return-dialog';

/** The steps that have a button of their own. */
type NextStep = Exclude<ReturnAction, 'reject'> | 'refund';

interface Step extends Pick<StatusTab, 'label' | 'hot'> {
  readonly value: string;
  readonly filter: Partial<AdminReturnFilter>;
  /** Only what still waits is worth a number. */
  readonly counted?: keyof AdminReturnCounts;
}

/** In the order in which it happens. */
const STEPS: readonly Step[] = [
  {
    value: 'Requested',
    label: 'return.status.Requested',
    filter: { status: 'Requested' },
    counted: 'requested',
    hot: true,
  },
  {
    value: 'Approved',
    label: 'returns.tab.Approved',
    filter: { status: 'Approved' },
    counted: 'approved',
  },
  {
    value: 'RefundDue',
    label: 'returns.tab.RefundDue',
    filter: { refundDue: true },
    counted: 'refundDue',
    hot: true,
  },
  {
    value: 'Done',
    label: 'returns.tab.Done',
    filter: { status: 'Received', refundDue: false },
  },
  { value: 'Rejected', label: 'returns.tab.Rejected', filter: { status: 'Rejected' } },
];

/** What customers give back. The choices are in the address. */
@Component({
  selector: 'app-admin-returns',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    LoadError,
    PageSkeleton,
    RefundDialog,
    ReturnDialog,
    ReturnStatusBadge,
    RowMenu,
    StatusTabs,
    TableFooter,
    TableModule,
    Tag,
    TextField,
  ],
  templateUrl: './returns.html',
  styleUrl: './returns.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminReturns {
  private readonly service = inject(AdminReturnService);
  private readonly ordersService = inject(AdminOrderService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly clipboard = inject(CopyService);
  private readonly document = inject(DOCUMENT);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(ReturnDialog);
  private readonly refundDialog = viewChild.required(RefundDialog);

  // From the query of the address, where people can write anything.
  readonly status = input<string>();
  readonly search = input<string>();
  readonly page = input<string>();

  private readonly step = computed(
    () => STEPS.find(({ value }) => value === this.status()) ?? null,
  );
  /** A status without a step, such as the cancelled ones. */
  private readonly otherStatus = computed(() =>
    this.step() ? null : (RETURN_STATUSES.find((status) => status === this.status()) ?? null),
  );
  protected readonly shownTab = computed(() => this.step()?.value ?? this.otherStatus());
  private readonly pageNumber = computed(() => Math.max(1, Math.trunc(Number(this.page())) || 1));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '' });

  protected readonly returns = rxResource({
    params: (): AdminReturnFilter => ({
      search: this.search(),
      ...(this.step()?.filter ?? { status: this.otherStatus() ?? undefined }),
      page: this.pageNumber(),
    }),
    stream: ({ params }) => this.service.find(params),
  });
  private readonly counts = rxResource({
    params: () => ({ search: this.search() }),
    stream: ({ params }) => this.service.count(params.search),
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
        count: counts && counted ? counts[counted] : null,
      })),
      ...(other ? [{ value: other, label: `return.status.${other}`, count: null } as const] : []),
    ];
  });

  private readonly canSeeOrder = computed(() => this.session.can('orders.read'));
  /** The order knows the payment that the money comes from. */
  private readonly canRefund = computed(
    () => this.canSeeOrder() && this.session.can('payments.refund'),
  );
  private readonly busy = signal(false);

  constructor() {
    effect(() => {
      this.form.setValue({ search: this.search() ?? '' });
    });
  }

  protected apply(): void {
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: {
        status: this.shownTab(),
        search: this.form.getRawValue().search.trim() || null,
      },
    });
  }

  /** What usually happens next. */
  protected nextOf(row: AdminReturn): NextStep | null {
    return (
      RETURN_ACTIONS[row.return.status].find((action) => action !== 'reject') ??
      (row.refundDue && this.canRefund() ? 'refund' : null)
    );
  }

  protected nextKey(next: NextStep) {
    return `returns.next.${next}` as const;
  }

  protected iconOf(next: NextStep): string {
    return next === 'refund' ? 'pi-replay' : RETURN_ACTION_ICONS[next];
  }

  protected reasonKey({ return: { reason } }: AdminReturn) {
    return `return.reason.${reason}` as const;
  }

  protected actionsOf(row: AdminReturn): readonly RowAction[] {
    const { id, orderId, status } = row.return;
    const phone = row.customer.phoneNumber;
    return [
      { label: 'returns.open', icon: 'pi-eye', link: ['/admin/returns', id] },
      ...(this.canSeeOrder()
        ? [
            {
              label: 'returns.openOrder',
              icon: 'pi-receipt',
              link: ['/admin/orders', orderId],
            } as const,
          ]
        : []),
      ...(phone
        ? [
            {
              label: 'orders.copyPhone',
              icon: 'pi-copy',
              run: () => void this.clipboard.copy(localPhoneNumber(phone)),
            } as const,
          ]
        : []),
      // The rest, after only a part was given back.
      ...(row.owed > 0 && row.return.refundedAmount > 0 && this.canRefund()
        ? [{ label: 'refund.do', icon: 'pi-replay', run: () => void this.refund(row) } as const]
        : []),
      ...(RETURN_ACTIONS[status].includes('reject')
        ? [
            {
              label: 'returns.do.reject',
              icon: RETURN_ACTION_ICONS.reject,
              run: () => void this.change('reject', row),
              danger: true,
            } as const,
          ]
        : []),
    ];
  }

  protected run(next: NextStep, row: AdminReturn): void {
    void (next === 'refund' ? this.refund(row) : this.change(next, row));
  }

  /** Asks first, because the customer is told about it and it can't be taken back. */
  private async change(action: ReturnAction, row: AdminReturn): Promise<void> {
    if (await this.dialog().open(action, row)) {
      this.toast.success('returns.changed', { number: row.return.orderNumber });
      this.leave(row, this.shownTab() === null);
    }
    // Without a change too: it may have been refused because somebody else was faster.
    this.reload();
  }

  private async refund(row: AdminReturn): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      const payment = refundablePayment(
        await firstValueFrom(this.ordersService.get(row.return.orderId)),
      );
      if (payment) {
        const amount = Math.min(row.owed, payment.refundable);
        const refund = await this.refundDialog().open(payment, amount, row.return.id);
        if (refund && refund.status !== 'Failed') {
          this.leave(row, this.shownTab() !== 'RefundDue');
        }
      } else {
        this.toast.error('returns.noPayment');
      }
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
      // Without an answer, the refund may have been made.
      this.reload();
    }
  }

  /** The button that was pressed may be gone. The page stays where it is, for the next return. */
  private leave({ return: { id } }: AdminReturn, stays: boolean): void {
    const next = stays
      ? this.document.getElementById(`return-${id}`)
      : this.heading().nativeElement;
    next?.focus({ preventScroll: true });

    if (!stays && this.pageNumber() > 1 && this.returns.value()?.items.length === 1) {
      // This page is empty now.
      void this.router.navigate([], {
        queryParams: { page: this.pageNumber() - 1 },
        queryParamsHandling: 'merge',
      });
    }
  }

  private reload(): void {
    this.returns.reload();
    this.counts.reload();
  }

  /** A row that changes keeps its elements, and the focus in them. */
  protected readonly byId = (_: number, row: AdminReturn): string => row.return.id;

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly AdminReturn[]): AdminReturn[] {
    return items as AdminReturn[];
  }
}
