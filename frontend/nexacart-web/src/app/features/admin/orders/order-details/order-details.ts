import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Tag } from 'primeng/tag';
import { SessionService } from '../../../../core/auth/services/session.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminOrder, AdminPayment } from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { addressOf, hasInvoice } from '../../../../core/orders/order.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { AddressLines } from '../../../../shared/components/address-lines/address-lines';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { OrderItems } from '../../../../shared/components/order-items/order-items';
import { OrderStatusBadge } from '../../../../shared/components/order-status/order-status';
import { PriceBreakdown } from '../../../../shared/components/price-breakdown/price-breakdown';
import { ShipmentLines } from '../../../../shared/components/shipment-lines/shipment-lines';
import { localPhoneNumber } from '../../../../shared/forms/validators';
import { OrderAction, OrderDialog } from '../order-dialog/order-dialog';
import { OrderHistory } from '../order-history/order-history';
import { RefundDialog } from '../refund-dialog/refund-dialog';

const ICONS: Readonly<Record<OrderAction, string>> = {
  Confirmed: 'pi-check',
  Processing: 'pi-box',
  Shipped: 'pi-truck',
  Delivered: 'pi-home',
  Cancelled: 'pi-times',
  Returned: 'pi-undo',
  Shipment: 'pi-pencil',
  Cash: 'pi-wallet',
};

/** One order, with everything an employee can do to it. */
@Component({
  selector: 'app-order-details',
  imports: [
    RouterLink,
    ButtonDirective,
    AddressLines,
    LoadError,
    ListSkeleton,
    OrderDialog,
    OrderHistory,
    OrderItems,
    OrderStatusBadge,
    PriceBreakdown,
    RefundDialog,
    ShipmentLines,
    Tag,
  ],
  templateUrl: './order-details.html',
  styleUrl: './order-details.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderDetails {
  private readonly toast = inject(ToastService);
  private readonly service = inject(AdminOrderService);
  private readonly session = inject(SessionService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly addressOf = addressOf;
  protected readonly hasInvoice = hasInvoice;
  protected readonly localPhoneNumber = localPhoneNumber;

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild.required(OrderDialog);
  private readonly refundDialog = viewChild.required(RefundDialog);

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly details = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.service.get(params),
  });
  protected readonly canChange = computed(() => this.session.can('orders.update-status'));
  protected readonly canRefund = computed(() => this.session.can('payments.refund'));
  protected readonly canSeeCustomer = computed(() => this.session.can('customers.read'));
  protected readonly canSeeReturns = computed(() => this.session.can('returns.manage'));
  /** The usual next step comes first. */
  protected readonly actions = computed<readonly OrderAction[]>(() => {
    if (!this.canChange() || !this.details.hasValue()) {
      return [];
    }
    const { nextStatuses, canCollectPayment } = this.details.value();
    return [
      ...nextStatuses.filter((status) => status !== 'Pending'),
      ...(canCollectPayment ? (['Cash'] as const) : []),
    ];
  });

  protected iconOf(action: OrderAction): string {
    return ICONS[action];
  }

  protected async refund(payment: AdminPayment): Promise<void> {
    const refund = await this.refundDialog().open(payment, payment.refundable);
    if (refund) {
      // The button that was pressed may be gone.
      this.heading()?.nativeElement.focus();
    }
    // Without an answer, the refund may have been made.
    this.details.reload();
  }

  protected async run(action: OrderAction, details: AdminOrder): Promise<void> {
    const changed = await this.dialog().open(action, details);
    if (changed) {
      this.details.set(changed);
      this.toast.success('orders.saved');
      // The button that was pressed may be gone.
      this.heading()?.nativeElement.focus();
    } else {
      // It may have been refused because somebody else changed the order.
      this.details.reload();
    }
  }
}
