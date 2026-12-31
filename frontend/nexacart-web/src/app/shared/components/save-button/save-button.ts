import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { errorKey } from '../../../core/api/models/api-error';
import { SessionService } from '../../../core/auth/services/session.service';
import { CatalogReference } from '../../../core/catalog/product.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../core/toast/toast.service';
import { WishlistService } from '../../../core/wishlist/wishlist.service';

/** Saves a product to the wishlist, or removes it. Guests are asked to sign in first. */
@Component({
  selector: 'app-save-button',
  imports: [ButtonDirective],
  templateUrl: './save-button.html',
  styleUrl: './save-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SaveButton {
  private readonly toast = inject(ToastService);
  private readonly wishlist = inject(WishlistService);
  private readonly session = inject(SessionService);
  private readonly router = inject(Router);
  private readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly product = input.required<CatalogReference>();
  /** Otherwise there is only an icon. */
  readonly withText = input(false);

  private readonly productId = computed(() => this.product().id);
  protected readonly saved = computed(() => this.wishlist.has(this.productId()));
  protected readonly label = computed(() =>
    this.t('wishlist.saveProduct', { name: this.i18n.nameOf(this.product()) }),
  );
  private readonly busy = signal(false);

  protected async toggle(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    try {
      await this.session.restore();
      if (this.session.user()) {
        await this.wishlist.set(this.productId(), !this.saved());
      } else {
        await this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      }
    } catch (error) {
      this.toast.error(errorKey(error));
    } finally {
      this.busy.set(false);
    }
  }
}
