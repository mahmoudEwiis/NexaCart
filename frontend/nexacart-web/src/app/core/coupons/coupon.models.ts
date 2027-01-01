import { CatalogLink } from '../catalog/store.models';
import { TranslationKey } from '../i18n/models/translation.models';

export const DISCOUNT_TYPES = ['Percentage', 'FixedAmount', 'FreeShipping'] as const;
export type DiscountType = (typeof DISCOUNT_TYPES)[number];

/** Scheduled ones start later. UsedUp means that the total limit is reached. */
export const COUPON_STATES = ['Active', 'Inactive', 'Scheduled', 'Expired', 'UsedUp'] as const;
export type CouponState = (typeof COUPON_STATES)[number];

/** Why a coupon does nothing for a cart, with the text that explains it. */
export const COUPON_PROBLEMS = {
  Inactive: 'error.coupon_inactive',
  NotStarted: 'error.coupon_not_started',
  Expired: 'error.coupon_expired',
  UsedUp: 'error.coupon_used_up',
  CustomerLimitReached: 'error.coupon_customer_limit',
  NoMatchingItems: 'error.coupon_no_matching_items',
  MinimumNotReached: 'error.coupon_minimum',
} as const satisfies Record<string, TranslationKey>;

/** The coupon of a cart. */
export interface CartCoupon {
  readonly code: string;
  /** Null when it works. */
  readonly problem: keyof typeof COUPON_PROBLEMS | null;
  /** Not in the subtotal of the cart yet. */
  readonly discount: number;
  readonly freeShipping: boolean;
}

/** What employees decide. Null means that there is no such limit. */
interface CouponTerms {
  readonly code: string;
  readonly discountType: DiscountType;
  /** In percent or in pounds, or null for free shipping. */
  readonly discountValue: number | null;
  readonly minimumOrderAmount: number | null;
  /** Only for percentages. */
  readonly maximumDiscountAmount: number | null;
  readonly startsAt: string | null;
  /** The first moment it no longer works. */
  readonly endsAt: string | null;
  readonly totalUsageLimit: number | null;
  readonly perCustomerUsageLimit: number | null;
}

export interface CouponDetails extends CouponTerms {
  /** For every product when this and the categories are empty. */
  readonly productIds: readonly string[];
  readonly categoryIds: readonly string[];
  readonly isActive: boolean;
}

interface SavedCoupon extends CouponTerms {
  readonly id: number;
  /** The one of this moment. */
  readonly state: CouponState;
  /** The number of orders that have it. */
  readonly usedCount: number;
}

export interface CouponSummary extends SavedCoupon {
  /** Whether it is only for some products or categories. */
  readonly isRestricted: boolean;
}

export interface Coupon extends SavedCoupon {
  readonly isActive: boolean;
  readonly products: readonly CatalogLink[];
  readonly categories: readonly CatalogLink[];
}

export interface CouponFilter {
  /** A part of the code. */
  readonly search?: string;
  readonly state?: CouponState;
  readonly page: number;
}

/** An order that has a coupon. */
export interface CouponUsage {
  readonly orderId: number;
  readonly orderNumber: string;
  readonly customerName: string;
  /** Zero for free shipping. */
  readonly discountAmount: number;
  readonly grandTotal: number;
  readonly usedAt: string;
}
