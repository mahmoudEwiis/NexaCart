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
import { errorKey } from '../../../core/api/models/api-error';
import { CartItem } from '../../../core/cart/cart.models';
import { CartService } from '../../../core/cart/cart.service';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { CouponBox } from '../../../shared/components/coupon-box/coupon-box';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { Price } from '../../../shared/components/price/price';
import { QuantitySelect } from '../../../shared/components/quantity-select/quantity-select';

@Component({
  selector: 'app-cart-page',
  imports: [
    RouterLink,
    ButtonDirective,
    ConfirmDialog,
    CouponBox,
    LoadError,
    Price,
    QuantitySelect,
  ],
  templateUrl: './cart-page.html',
  styleUrls: ['../../../shared/styles/page.scss', './cart-page.scss'],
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
  protected readonly error = signal<TranslationKey | null>(null);

  constructor() {
    // Prices and stock may have changed. The first load is up to the service.
    if (this.service.cart() || this.service.error()) {
      void this.service.reload();
    }
  }

  protected async setQuantity(
    item: CartItem,
    quantity: number,
    select: QuantitySelect,
  ): Promise<void> {
    if (!(await this.save(() => this.service.setQuantity(item.id, quantity)))) {
      select.reset();
    }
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
