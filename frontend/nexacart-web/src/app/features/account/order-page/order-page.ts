import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { addressOf } from '../../../core/orders/order.models';
import { OrderService } from '../../../core/orders/order.service';
import { AddressLines } from '../../../shared/components/address-lines/address-lines';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { OrderItems } from '../../../shared/components/order-items/order-items';
import { OrderStatusBadge } from '../../../shared/components/order-status/order-status';
import { PriceBreakdown } from '../../../shared/components/price-breakdown/price-breakdown';
import { ShipmentLines } from '../../../shared/components/shipment-lines/shipment-lines';

/** One order of the customer. */
@Component({
  selector: 'app-order-page',
  imports: [
    RouterLink,
    AddressLines,
    LoadError,
    OrderItems,
    OrderStatusBadge,
    PriceBreakdown,
    ShipmentLines,
  ],
  templateUrl: './order-page.html',
  styleUrls: ['../../../shared/styles/page.scss', '../../../shared/styles/order.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderPage {
  private readonly orders = inject(OrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly addressOf = addressOf;

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly order = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.orders.get(params),
  });
}
