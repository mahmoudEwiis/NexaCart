import { StockStatus } from '../inventory/inventory.models';
import { StoredImage } from './catalog.models';
import { CatalogReference, ProductImage } from './product.models';

/** A category or brand with a page of its own. */
export interface CatalogLink extends CatalogReference {
  readonly slug: string;
}

/** A category that customers can see, with the ones below it. */
export interface StoreCategory extends CatalogLink {
  readonly description: string | null;
  readonly descriptionAr: string | null;
  readonly image: StoredImage | null;
  readonly children: readonly StoreCategory[];
}

export interface StoreBrand extends CatalogLink {
  readonly logo: StoredImage | null;
}

/** A product in a list. The price is the lowest one of its variants, with the price it was reduced from, if any. */
export interface StoreProductSummary extends CatalogLink {
  readonly image: StoredImage | null;
  readonly brand: CatalogLink | null;
  readonly price: number;
  readonly maxPrice: number;
  readonly compareAtPrice: number | null;
  /** Whether at least one variant can be bought right now. */
  readonly inStock: boolean;
  /** The only variant, or null when the customer has to choose one. */
  readonly variantId: string | null;
  /** The average of the reviews, or null without any. */
  readonly rating: number | null;
  readonly reviewCount: number;
}

/** What a customer chooses, such as the color black. */
export interface VariantAttribute {
  readonly attributeId: string;
  readonly name: string;
  readonly nameAr: string | null;
  readonly value: string;
  readonly valueAr: string | null;
}

export interface StoreVariant {
  readonly id: string;
  readonly sku: string;
  readonly price: number;
  readonly compareAtPrice: number | null;
  readonly attributes: readonly VariantAttribute[];
  readonly stock: StockStatus;
  /** Only known when there are few. */
  readonly quantityLeft: number | null;
}

export interface StoreProduct extends CatalogLink {
  readonly description: string | null;
  readonly descriptionAr: string | null;
  readonly metaTitle: string | null;
  readonly metaDescription: string | null;
  readonly brand: CatalogLink | null;
  readonly categories: readonly CatalogLink[];
  /** The ones on sale, in the order to show them. There is always at least one. */
  readonly variants: readonly StoreVariant[];
  readonly images: readonly ProductImage[];
  /** The average of the reviews, or null without any. */
  readonly rating: number | null;
  readonly reviewCount: number;
}

export type ProductSort = 'newest' | 'best-selling' | 'price-asc' | 'price-desc';
export const PRODUCT_SORTS: readonly ProductSort[] = [
  'newest',
  'best-selling',
  'price-asc',
  'price-desc',
];

/** What customers narrow a list with. */
export interface ProductFilters {
  readonly brandIds: readonly string[];
  readonly minPrice: number | null;
  readonly maxPrice: number | null;
  /** Only the products with a reduced price. */
  readonly onSale: boolean;
  /** Only the products that can be bought right now. */
  readonly inStock: boolean;
  /** Only the products with at least this many stars on average. */
  readonly minRating: number | null;
}

/** The lowest ratings that customers can ask for. */
export const RATING_CHOICES: readonly number[] = [4, 3, 2];

export interface StoreQuery extends Partial<ProductFilters> {
  readonly search?: string;
  readonly categoryId?: string;
  readonly sort?: ProductSort;
  readonly page?: number;
  readonly pageSize?: number;
}
