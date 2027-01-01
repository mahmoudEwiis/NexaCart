import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { CartService } from '../../../core/cart/cart.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { NotificationService } from '../../../core/notifications/notification.service';
import { Order, addressOf, hasInvoice } from '../../../core/orders/order.models';
import { OrderService } from '../../../core/orders/order.service';
import { ToastService } from '../../../core/toast/toast.service';
import { AddressLines } from '../../../shared/components/address-lines/address-lines';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { OrderItems } from '../../../shared/components/order-items/order-items';
import { OrderStatusBadge } from '../../../shared/components/order-status/order-status';
import { PriceBreakdown } from '../../../shared/components/price-breakdown/price-breakdown';
import { PayButton } from '../../../shared/components/pay-button/pay-button';
import { ShipmentLines } from '../../../shared/components/shipment-lines/shipment-lines';
import { CancelDialog } from '../cancel-dialog/cancel-dialog';
import { OrderReturns } from '../order-returns/order-returns';
import { Message } from 'primeng/message';
import { ListSkeleton } from '../../../shared/components/list-skeleton/list-skeleton';
import { OrderProgress } from '../../../shared/components/order-progress/order-progress';

/** One order of the customer. */
@Component({
  selector: 'app-order-page',
  imports: [
    RouterLink,
    ButtonDirective,
    AddressLines,
    CancelDialog,
    LoadError,
    OrderItems,
    OrderReturns,
    OrderStatusBadge,
    PayButton,
    PriceBreakdown,
    ShipmentLines,
    Message,
    ListSkeleton,
    OrderProgress,
  ],
  templateUrl: './order-page.html',
  styleUrl: './order-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderPage {
  private readonly toast = inject(ToastService);
  private readonly orders = inject(OrderService);
  private readonly cart = inject(CartService);
  private readonly router = inject(Router);
  private readonly notifications = inject(NotificationService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly addressOf = addressOf;
  protected readonly hasInvoice = hasInvoice;

  private readonly heading = viewChild<ElementRef<HTMLElement>>('heading');
  private readonly dialog = viewChild(CancelDialog);

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly order = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.orders.get(params),
  });
  /** Employees take care of refunds that failed. */
  protected readonly refunds = computed(() =>
    this.order.hasValue()
      ? this.order.value().refunds.filter(({ status }) => status !== 'Failed')
      : [],
  );
  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  constructor() {
    // Whoever sees the order, also after an email, knows what the notifications say.
    effect(() => {
      if (this.order.hasValue()) {
        const { id } = this.order.value();
        untracked(() => void this.notifications.readOrder(id));
      }
    });
  }

  /** Fills the cart, where the customer sees today's prices and what didn't fit. */
  protected async reorder(order: Order): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.cart.reorder(order.id);
      await this.router.navigateByUrl('/cart');
    } catch (failure) {
      this.error.set(errorKey(failure));
    } finally {
      this.busy.set(false);
    }
  }

  protected async cancel(): Promise<void> {
    const order = await this.dialog()!.open();
    if (order) {
      this.order.set(order);
      this.toast.success('order.cancel.done');
      // The button that was pressed is gone.
      this.heading()?.nativeElement.focus();
    } else {
      // It may have been refused because the store already prepares the order.
      this.order.reload();
    }
  }
}
