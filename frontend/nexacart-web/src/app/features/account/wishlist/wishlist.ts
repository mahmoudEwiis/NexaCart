import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { PagedResult } from '../../../core/api/models/api.models';
import { CartService } from '../../../core/cart/cart.service';
import { StoreProductSummary } from '../../../core/catalog/store.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { WishlistService } from '../../../core/wishlist/wishlist.service';
import { ToastService } from '../../../core/toast/toast.service';
import { LoadError } from '../../../shared/components/load-error/load-error';
import { Pager } from '../../../shared/components/pager/pager';
import { ProductGridSkeleton } from '../../../shared/components/product-grid-skeleton/product-grid-skeleton';
import { ProductGrid } from '../../../shared/components/product-grid/product-grid';
import { Message } from 'primeng/message';
import { EmptyState } from '../../../shared/components/empty-state/empty-state';

@Component({
  selector: 'app-wishlist',
  imports: [
    RouterLink,
    ButtonDirective,
    LoadError,
    Pager,
    ProductGrid,
    ProductGridSkeleton,
    Message,
    EmptyState,
  ],
  templateUrl: './wishlist.html',
  styleUrl: './wishlist.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Wishlist {
  private readonly toast = inject(ToastService);
  private readonly wishlist = inject(WishlistService);
  private readonly cart = inject(CartService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** From the address, where people can write anything. */
  readonly page = input<string>();
  private readonly pageNumber = computed(() => Math.max(1, Math.trunc(Number(this.page())) || 1));

  protected readonly products = rxResource({
    params: () => this.pageNumber(),
    stream: ({ params }) => this.wishlist.find(params),
  });
  /** Keeps the last list while the next one is loading, so the page doesn't jump. */
  protected readonly shown = linkedSignal<
    PagedResult<StoreProductSummary> | undefined,
    PagedResult<StoreProductSummary> | undefined
  >({
    source: () => (this.products.hasValue() ? this.products.value() : undefined),
    computation: (loaded, previous) => loaded ?? previous?.value,
  });

  protected readonly busy = signal(false);
  protected readonly error = signal<TranslationKey | null>(null);

  protected remove(product: StoreProductSummary): Promise<void> {
    return this.takeOut(() => this.wishlist.set(product.id, false));
  }

  protected async moveToCart(product: StoreProductSummary, variantId: number): Promise<void> {
    await this.takeOut(async () => {
      await this.cart.add(variantId, 1);
      this.toast.success('cart.added', {}, { label: 'cart.view', url: '/cart' });
      await this.wishlist.set(product.id, false);
    });
  }

  protected focusHeading(): void {
    this.heading().nativeElement.focus();
  }

  private async takeOut(change: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await change();
      // The button that was pressed is about to disappear.
      this.focusHeading();
    } catch (error) {
      this.error.set(errorKey(error));
    } finally {
      this.busy.set(false);
    }

    if (!this.error() && this.shown()?.items.length === 1 && this.pageNumber() > 1) {
      await this.router.navigate([], { queryParams: { page: this.pageNumber() - 1 } });
    } else {
      this.products.reload();
    }
  }
}
