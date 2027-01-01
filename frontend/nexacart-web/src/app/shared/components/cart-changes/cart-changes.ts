import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { CartMergeChange } from '../../../core/cart/cart.models';
import { CartService } from '../../../core/cart/cart.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Says which items of the guest's cart or of an earlier order didn't fit in the cart, until the customer has read it. */
@Component({
  selector: 'app-cart-changes',
  imports: [ButtonDirective, Message],
  templateUrl: './cart-changes.html',
  styleUrl: './cart-changes.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CartChanges {
  protected readonly cart = inject(CartService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  protected reasonOf({ reason, quantity }: CartMergeChange): string {
    return this.t(`cart.merge.${reason}`, { quantity });
  }
}
