import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderService } from '../../../core/orders/order.service';
import { AddressLines } from '../../../shared/components/address-lines/address-lines';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { OrderStatusBadge } from '../../../shared/components/order-status/order-status';
import { PriceBreakdown } from '../../../shared/components/price-breakdown/price-breakdown';

/** One order of the customer. */
@Component({
  selector: 'app-order-page',
  imports: [RouterLink, AddressLines, LoadError, OrderStatusBadge, PriceBreakdown],
  templateUrl: './order-page.html',
  styleUrls: ['../../../shared/styles/page.scss', './order-page.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderPage {
  private readonly orders = inject(OrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly order = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.orders.get(params),
  });
  protected readonly address = computed(() => {
    if (!this.order.hasValue()) {
      return null;
    }
    const {
      governorateName: name,
      governorateNameAr: nameAr,
      ...rest
    } = this.order.value().address;
    return { ...rest, governorate: { name, nameAr } };
  });
}
