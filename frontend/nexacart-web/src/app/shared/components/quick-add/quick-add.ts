import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { CartService } from '../../../core/cart/cart.service';
import { StoreProductSummary } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../core/toast/toast.service';

/** Adds one piece of a product to the cart from its card. With several variants, it leads to the page to choose one. */
@Component({
  selector: 'app-quick-add',
  imports: [ButtonDirective, RouterLink],
  templateUrl: './quick-add.html',
  styleUrl: './quick-add.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class QuickAdd {
  private readonly cart = inject(CartService);
  private readonly toast = inject(ToastService);
  private readonly i18n = inject(I18nService);

  readonly product = input.required<StoreProductSummary>();

  protected readonly busy = signal(false);
  protected readonly label = computed(() =>
    this.i18n.t(this.product().variantId === null ? 'cart.chooseProduct' : 'cart.addProduct', {
      name: this.i18n.nameOf(this.product()),
    }),
  );

  protected async add(variantId: number): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      await this.cart.add(variantId, 1);
      this.toast.success('cart.added', {}, { label: 'cart.view', url: '/cart' });
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}
