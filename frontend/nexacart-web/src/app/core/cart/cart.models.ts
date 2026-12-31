import { StoredImage } from '../catalog/catalog.models';
import { CatalogLink, VariantAttribute } from '../catalog/store.models';
import { CartCoupon } from '../coupons/coupon.models';

/** Of the same variant. The same limit as CartRules.cs in the API. */
export const MAX_QUANTITY = 10;

/** Why an item can't be ordered as it is. NotEnoughStock means that something is left, but less than the quantity. */
export type CartItemProblem = 'Unavailable' | 'OutOfStock' | 'NotEnoughStock';

/** What a line in the cart and a change to it have in common. */
export interface CartVariant {
  readonly variantId: number;
  readonly sku: string;
  readonly product: CatalogLink;
  readonly attributes: readonly VariantAttribute[];
}

export interface CartItem extends CartVariant {
  readonly id: number;
  readonly image: StoredImage | null;
  /** The one of this moment. */
  readonly price: number;
  readonly compareAtPrice: number | null;
  readonly quantity: number;
  /** The highest quantity that can be ordered now. */
  readonly maxQuantity: number;
  readonly lineTotal: number;
  readonly problem: CartItemProblem | null;
}

export interface Cart {
  readonly items: readonly CartItem[];
  /** The sum of the quantities. */
  readonly itemCount: number;
  /** Leaves out what is unavailable or out of stock. */
  readonly subtotal: number;
  readonly canCheckout: boolean;
  /** An order isn't accepted while it has a problem. */
  readonly coupon: CartCoupon | null;
}

/** An item, of the guest's cart or of an earlier order, that didn't fit in the customer's cart in full. */
export interface CartMergeChange extends CartVariant {
  /** With what the cart already had. */
  readonly requested: number;
  /** What the cart has now. */
  readonly quantity: number;
  readonly reason: CartItemProblem | 'QuantityLimit' | 'CartFull';
}

export interface CartMergeResult {
  readonly cart: Cart;
  readonly changes: readonly CartMergeChange[];
}
