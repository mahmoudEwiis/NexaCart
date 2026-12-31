import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderShipment } from '../../../core/orders/order.models';

/** Who brings an order, and how to ask them about it. */
@Component({
  selector: 'app-shipment-lines',
  template: `
    <p>
      <bdi>{{ shipment().carrierName }}</bdi>
    </p>
    @if (shipment().trackingNumber; as number) {
      <p>
        {{ t('order.trackingNumber') }}: <bdi>{{ number }}</bdi>
      </p>
    }
  `,
  styles: `
    :host {
      display: grid;
      overflow-wrap: anywhere;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShipmentLines {
  protected readonly t = inject(I18nService).t;

  readonly shipment = input.required<OrderShipment>();
}
