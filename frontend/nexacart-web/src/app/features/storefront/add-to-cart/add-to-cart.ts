import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { MAX_QUANTITY } from '../../../core/cart/cart.models';
import { CartService } from '../../../core/cart/cart.service';
import { StoreVariant } from '../../../core/catalog/store.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../core/toast/toast.service';
import { QuantitySelect } from '../../../shared/components/quantity-select/quantity-select';

@Component({
  selector: 'app-add-to-cart',
  imports: [ButtonDirective, QuantitySelect],
  templateUrl: './add-to-cart.html',
  styleUrl: './add-to-cart.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddToCart {
  private readonly toast = inject(ToastService);
  private readonly cart = inject(CartService);
  protected readonly t = inject(I18nService).t;

  readonly variant = input.required<StoreVariant>();

  protected readonly max = computed(() =>
    Math.min(this.variant().quantityLeft ?? MAX_QUANTITY, MAX_QUANTITY),
  );
  protected readonly busy = signal(false);
  // These belong to the chosen variant.
  protected readonly quantity = linkedSignal({ source: this.variant, computation: () => 1 });
  protected readonly error = linkedSignal<StoreVariant, TranslationKey | null>({
    source: this.variant,
    computation: () => null,
  });

  protected async add(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.error.set(null);
    try {
      await this.cart.add(this.variant().id, this.quantity());
      this.toast.success('cart.added', {}, { label: 'cart.view', url: '/cart' });
    } catch (error) {
      this.error.set(errorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}
