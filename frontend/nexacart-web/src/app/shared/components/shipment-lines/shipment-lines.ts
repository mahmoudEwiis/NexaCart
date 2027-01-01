import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderShipment } from '../../../core/orders/order.models';

/** Who brings an order, and how to ask them about it. */
@Component({
  selector: 'app-shipment-lines',
  templateUrl: './shipment-lines.html',
  styleUrl: './shipment-lines.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShipmentLines {
  protected readonly t = inject(I18nService).t;

  readonly shipment = input.required<OrderShipment>();
}
