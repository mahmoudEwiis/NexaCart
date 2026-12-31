import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { OrderService } from '../../../core/orders/order.service';
import { LoadError } from '../../../shared/components/load-error/load-error';

/** Where the checkout ends. The order is in the address, so the page can be reloaded. */
@Component({
  selector: 'app-order-placed',
  imports: [RouterLink, ButtonDirective, LoadError],
  template: `
    @if (order.error(); as error) {
      <app-load-error [error]="error" (retry)="order.reload()" />
    } @else if (order.hasValue()) {
      @let placed = order.value();
      <i class="pi pi-check-circle" aria-hidden="true"></i>
      <h1>{{ t('placed.title') }}</h1>
      <p>
        {{ t('order.number') }}&ngsp;
        <bdi class="name">{{ placed.number }}</bdi>
      </p>
      <p>{{ t('placed.next') }}</p>
      @if (placed.paymentMethod === 'CashOnDelivery') {
        <p>{{ t('placed.cash', { total: i18n.formatPrice(placed.grandTotal) }) }}</p>
      }
      <div class="buttons">
        <a pButton [routerLink]="['/account/orders', placed.id]">{{ t('placed.view') }}</a>
        <a pButton severity="secondary" routerLink="/products">{{ t('cart.continue') }}</a>
      </div>
    }
  `,
  styleUrl: '../../../shared/styles/page.scss',
  styles: `
    :host {
      justify-items: center;
      gap: 1rem;
      padding-block: 2rem;
      text-align: center;
    }

    .pi {
      color: var(--brand);
      font-size: 3.5rem;
    }

    .buttons {
      justify-content: center;
      margin-block-start: 0.5rem;
    }
  `,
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
