import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { errorKey } from '../../../core/api/models/api-error';
import { CartItem } from '../../../core/cart/cart.models';
import { CartService } from '../../../core/cart/cart.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { CheckoutSteps } from '../../../shared/components/checkout-steps/checkout-steps';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { CouponBox } from '../../../shared/components/coupon-box/coupon-box';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { OrderSkeleton } from '../../../shared/components/order-skeleton/order-skeleton';
import { Price } from '../../../shared/components/price/price';
import { QuantityField } from '../../../shared/components/quantity-field/quantity-field';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';

@Component({
  selector: 'app-cart-page',
  imports: [
    RouterLink,
    ButtonDirective,
    CheckoutSteps,
    ConfirmDialog,
    CouponBox,
    LoadError,
    Message,
    OrderSkeleton,
    Price,
    QuantityField,
    EmptyState,
  ],
  templateUrl: './cart-page.html',
  styleUrls: [
    '../../../shared/styles/page.scss',
    '../../../shared/styles/with-summary.scss',
    './cart-page.scss',
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CartPage {
  protected readonly service = inject(CartService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly confirmation = viewChild.required(ConfirmDialog);

  /** Prevents pressing a button again while the item is on its way out. */
  protected readonly removing = signal(false);
  /** The quantities that are on their way to the server, by item. */
  protected readonly wanted = signal<ReadonlyMap<string, number>>(new Map());
  protected readonly error = signal<TranslationKey | null>(null);

  constructor() {
    // Prices and stock may have changed. The first load is up to the service.
    if (this.service.cart() || this.service.error()) {
      void this.service.reload();
    }
  }

  /** Sends one change at a time. While the customer goes on pressing, only the last quantity counts. */
  protected async setQuantity(
    { id }: CartItem,
    quantity: number,
    field: QuantityField,
  ): Promise<void> {
    const sending = this.wanted().has(id);
    this.want(id, quantity);
    if (sending) {
      return;
    }

    let next: number | undefined;
    let saved = true;
    while (saved && next !== this.wanted().get(id)) {
      const sent = this.wanted().get(id)!;
      next = sent;
      saved = await this.save(() => this.service.setQuantity(id, sent));
    }
    this.want(id, null);
    if (!saved) {
      const kept = this.service.cart()?.items.find((item) => item.id === id);
      field.quantity.set(kept?.quantity ?? 1);
    }
  }

  private want(id: string, quantity: number | null): void {
    const wanted = new Map(this.wanted());
    if (quantity === null) {
      wanted.delete(id);
    } else {
      wanted.set(id, quantity);
    }
    this.wanted.set(wanted);
  }

  protected remove(item: CartItem): Promise<void> {
    return this.takeOut(() => this.service.remove(item.id));
  }

  protected async clear(): Promise<void> {
    if (await this.confirmation().ask()) {
      await this.takeOut(() => this.service.clear());
    }
  }

  private async takeOut(change: () => Promise<void>): Promise<void> {
    this.removing.set(true);
    if (await this.save(change)) {
      // The button that was pressed is gone.
      this.heading().nativeElement.focus();
    }
    this.removing.set(false);
  }

  private async save(change: () => Promise<void>): Promise<boolean> {
    this.error.set(null);
    try {
      await change();
      return true;
    } catch (error) {
      this.error.set(errorKey(error));
      // The cart on the screen may be out of date, for example after a change in another tab.
      await this.service.reload();
      return false;
    }
  }
}
