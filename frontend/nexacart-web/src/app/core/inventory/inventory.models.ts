import { StoredImage } from '../catalog/catalog.models';
import { CatalogReference } from '../catalog/product.models';
import { VariantAttribute } from '../catalog/store.models';

/** Low means that something is left, but no more than the threshold. */
export type StockStatus = 'InStock' | 'LowStock' | 'OutOfStock';
export const STOCK_STATUSES: readonly StockStatus[] = ['InStock', 'LowStock', 'OutOfStock'];

/** The same limit as InventoryRules.cs in the API. */
export const REASON_MAX_LENGTH = 300;

/** The stock of one variant. */
export interface InventoryItem {
  readonly variantId: string;
  readonly sku: string;
  readonly product: CatalogReference;
  readonly image: StoredImage | null;
  readonly attributes: readonly VariantAttribute[];
  /** False when the variant or its product isn't sold any more. */
  readonly isActive: boolean;
  /** What is in the store, including what is reserved for orders. */
  readonly onHand: number;
  readonly reserved: number;
  /** What can be sold. */
  readonly available: number;
  readonly lowStockThreshold: number;
  readonly status: StockStatus;
}

export interface InventoryFilter {
  /** A part of the product's name or of the SKU. */
  readonly search?: string;
  readonly status?: StockStatus;
  readonly productId?: string;
  readonly page: number;
  readonly pageSize?: number;
}

/** What employees do by hand. */
export type AdjustmentType =
  'StockReceived' | 'StockAdjustmentIncrease' | 'StockAdjustmentDecrease';
export const ADJUSTMENT_TYPES: readonly AdjustmentType[] = [
  'StockReceived',
  'StockAdjustmentIncrease',
  'StockAdjustmentDecrease',
];

export interface StockAdjustment {
  readonly variantId: string;
  readonly type: AdjustmentType;
  /** Always positive. */
  readonly quantity: number;
  /** Only received stock can go without one. */
  readonly reason: string | null;
}

/** Why a stock changed. The other types belong to orders. */
export type StockChangeType =
  AdjustmentType | 'OrderReservation' | 'ReservationRelease' | 'OrderDeduction' | 'ReturnRestock';
export const STOCK_CHANGE_TYPES: readonly StockChangeType[] = [
  ...ADJUSTMENT_TYPES,
  'OrderReservation',
  'ReservationRelease',
  'OrderDeduction',
  'ReturnRestock',
];

export interface StockChange {
  readonly id: number;
  readonly variantId: string;
  readonly sku: string;
  readonly product: CatalogReference;
  readonly type: StockChangeType;
  /** Negative when stock was taken away. */
  readonly onHandChange: number;
  readonly reservedChange: number;
  readonly onHandAfter: number;
  readonly reservedAfter: number;
  /** Null when no order did it. */
  readonly orderId: string | null;
  readonly orderNumber: string | null;
  readonly reason: string | null;
  /** Null when the system did it. */
  readonly userName: string | null;
  readonly createdAt: string;
}

/** What a change did to the quantity on hand. Reserving a piece, or ending that, does nothing to it. */
export type StockChangeKind = 'Added' | 'Removed' | 'Reserved';
export const STOCK_CHANGE_KINDS: readonly StockChangeKind[] = ['Added', 'Removed', 'Reserved'];

export interface StockChangeFilter {
  readonly productId?: string;
  readonly variantId?: string;
  readonly kind?: StockChangeKind;
  readonly type?: StockChangeType;
  /** From this moment on. */
  readonly fromDate?: string;
  /** Up to, but not including, this moment. */
  readonly toDate?: string;
  readonly page: number;
  readonly pageSize?: number;
}

/** What changed the quantity on hand of one variant on one day. */
export interface StockDay {
  readonly variantId: string;
  readonly day: string;
  readonly added: number;
  readonly removed: number;
  /** The part of what was removed that left with orders. */
  readonly shipped: number;
}

/** The last days of a product, up to and including today. Days without a change are left out. */
export interface StockActivity {
  readonly from: string;
  readonly to: string;
  readonly changes: readonly StockDay[];
}
