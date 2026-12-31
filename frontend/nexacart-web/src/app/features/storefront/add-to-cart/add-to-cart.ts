import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { MAX_QUANTITY } from '../../../core/cart/cart.models';
import { CartService } from '../../../core/cart/cart.service';
import { StoreVariant } from '../../../core/catalog/store.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { QuantitySelect } from '../../../shared/components/quantity-select/quantity-select';

@Component({
  selector: 'app-add-to-cart',
  imports: [RouterLink, ButtonDirective, QuantitySelect],
  template: `
    @if (variant().stock !== 'OutOfStock') {
      <div class="controls">
        <app-quantity-select [(quantity)]="quantity" [max]="max()" />
        <button
          pButton
          type="button"
          loadingIcon="pi pi-spin pi-spinner"
          [loading]="busy()"
          (click)="add()"
        >
          <i class="pi pi-shopping-cart" aria-hidden="true"></i>
          {{ t('cart.add') }}
        </button>
      </div>
    }
    <div role="status">
      @if (added()) {
        <p class="added">
          {{ t('cart.added') }} <a routerLink="/cart">{{ t('cart.view') }}</a>
        </p>
      }
    </div>
    @if (error(); as text) {
      <p class="error" role="alert">{{ t(text) }}</p>
    }
  `,
  styles: `
    .controls {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem 1rem;
    }

    button {
      flex: 1;
      min-inline-size: 11rem;
      max-inline-size: 20rem;
    }

    .added,
    .error {
      margin-block-start: 0.75rem;
      font-weight: 500;
    }

    .added {
      color: var(--brand);
    }

    .error {
      color: var(--danger);
    }

    a {
      text-decoration: underline;
      text-underline-offset: 0.25em;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AddToCart {
  private readonly cart = inject(CartService);
  protected readonly t = inject(I18nService).t;

  readonly variant = input.required<StoreVariant>();

  protected readonly max = computed(() =>
    Math.min(this.variant().quantityLeft ?? MAX_QUANTITY, MAX_QUANTITY),
  );
  protected readonly busy = signal(false);
  // These belong to the chosen variant.
  protected readonly quantity = linkedSignal({ source: this.variant, computation: () => 1 });
  protected readonly added = linkedSignal({ source: this.variant, computation: () => false });
  protected readonly error = linkedSignal<StoreVariant, TranslationKey | null>({
    source: this.variant,
    computation: () => null,
  });

  protected async add(): Promise<void> {
    if (this.busy()) {
      return;
    }

    const variant = this.variant();
    this.busy.set(true);
    this.added.set(false);
    this.error.set(null);
    try {
      await this.cart.add(variant.id, this.quantity());
      this.added.set(this.variant() === variant);
    } catch (error) {
      this.error.set(errorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}
