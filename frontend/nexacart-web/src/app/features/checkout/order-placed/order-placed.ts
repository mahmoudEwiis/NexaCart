import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderService } from '../../../core/orders/order.service';
import { CheckoutSteps } from '../../../shared/components/checkout-steps/checkout-steps';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { PageSkeleton } from '../../../shared/components/page-skeleton/page-skeleton';

/** Where the checkout ends. The order is in the address, so the page can be reloaded. */
@Component({
  selector: 'app-order-placed',
  imports: [RouterLink, ButtonDirective, CheckoutSteps, LoadError, Message, PageSkeleton],
  templateUrl: './order-placed.html',
  styleUrls: ['../../../shared/styles/page.scss', '../../../shared/styles/result.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderPlaced {
  private readonly orders = inject(OrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  /** From the route. */
  readonly id = input.required<string>();

  protected readonly order = rxResource({
    params: () => Number(this.id()),
    stream: ({ params }) => this.orders.get(params),
  });
}
