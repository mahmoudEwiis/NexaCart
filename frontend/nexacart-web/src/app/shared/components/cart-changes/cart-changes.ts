import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { CartMergeChange } from '../../../core/cart/cart.models';
import { CartService } from '../../../core/cart/cart.service';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** Says which items of the guest's cart didn't fit after signing in, until the customer has read it. */
@Component({
  selector: 'app-cart-changes',
  template: `
    <div role="status">
      @if (cart.mergeChanges(); as changes) {
        @if (changes.length > 0) {
          <div class="bar">
            <p>{{ t('cart.merge.text') }}</p>
            <ul>
              @for (change of changes; track change.variantId) {
                <li>
                  <bdi>{{ i18n.nameOf(change.product) }}</bdi>
                  @for (value of change.attributes; track value.attributeId) {
                    <span aria-hidden="true"> · </span>
                    <bdi>{{ i18n.textOf(value.value, value.valueAr) }}</bdi>
                  }
                  –
                  {{ reasonOf(change) }}
                </li>
              }
            </ul>
            <button type="button" (click)="cart.dismissMergeChanges()">
              {{ t('cart.merge.dismiss') }}
            </button>
          </div>
        }
      }
    </div>
  `,
  styleUrl: '../email-reminder/email-reminder.scss',
  styles: `
    ul {
      flex-basis: 100%;
    }
  `,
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
