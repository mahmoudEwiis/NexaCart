import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderItem } from '../../../core/orders/order.models';

/** What was ordered, with the names and prices of that moment. */
@Component({
  selector: 'app-order-items',
  imports: [RouterLink],
  templateUrl: './order-items.html',
  styleUrl: './order-items.scss',
  host: { '[class.plain]': 'forEmployees()' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderItems {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly items = input.required<readonly OrderItem[]>();
  /** Employees look for the SKU, and don't shop here. */
  readonly forEmployees = input(false);
  /** The customer has the products, and can say what they think of them. */
  readonly delivered = input(false);
}
