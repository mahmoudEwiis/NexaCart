import { StockStatus } from '../inventory/inventory.models';
import { CatalogDetails, StoredImage } from './catalog.models';

/** A category or brand that a product belongs to. */
export interface CatalogReference {
  readonly id: string;
  readonly name: string;
  readonly nameAr: string | null;
}

/** Something that customers choose by, such as Color or Size. */
export type ProductAttribute = CatalogReference;

export interface AttributeDetails {
  readonly name: string;
  readonly nameAr: string | null;
}

/** The same limits as ProductRules.cs in the API. */
export const MAX_ATTRIBUTES = 3;
export const MAX_VARIANTS = 100;
export const MAX_IMAGES = 10;

/** Archived products are kept for old orders. Customers only see the published ones. Employees read draft as hidden. */
export type ProductStatus = 'draft' | 'published' | 'archived';
export const PRODUCT_STATUSES: readonly ProductStatus[] = ['draft', 'published', 'archived'];

/** How the server stores the status. */
export interface ProductFlags {
  readonly isActive: boolean;
  readonly isPublished: boolean;
}

export const statusOf = ({ isActive, isPublished }: ProductFlags): ProductStatus =>
  !isActive ? 'archived' : isPublished ? 'published' : 'draft';

export interface ProductSummary extends ProductFlags {
  readonly id: string;
  readonly name: string;
  readonly nameAr: string | null;
  readonly image: StoredImage | null;
  readonly brand: CatalogReference | null;
  readonly variantCount: number;
  readonly minPrice: number;
  readonly maxPrice: number;
  /** What can be sold, of all its variants together. */
  readonly available: number;
  readonly stockStatus: StockStatus;
}

export interface AttributeValue {
  readonly attributeId: string;
  readonly value: string;
  readonly valueAr: string | null;
}

/** What customers buy, such as the black T-shirt in size M. */
export interface ProductVariant {
  /** Null for a new one. */
  readonly id: string | null;
  readonly sku: string;
  readonly price: number;
  /** The price before the reduction, if there is one. */
  readonly compareAtPrice: number | null;
  readonly isActive: boolean;
  /** Every variant of a product has a value for the same attributes. */
  readonly attributes: readonly AttributeValue[];
}

export interface ProductImage {
  readonly id: string;
  readonly image: StoredImage;
  /** The one in lists. */
  readonly isPrimary: boolean;
}

export interface ProductDetails extends CatalogDetails, ProductFlags {
  readonly metaTitle: string | null;
  readonly metaDescription: string | null;
  readonly brandId: string | null;
  readonly categoryIds: readonly string[];
  /** In the order to show them. Saving deletes the ones that are left out. */
  readonly variants: readonly ProductVariant[];
}

export interface Product extends Omit<ProductDetails, 'brandId' | 'categoryIds'> {
  readonly id: string;
  readonly slug: string;
  readonly brand: CatalogReference | null;
  readonly categories: readonly CatalogReference[];
  readonly images: readonly ProductImage[];
  /** The average of the reviews, or null without any. */
  readonly rating: number | null;
  readonly reviewCount: number;
  readonly createdAt: string;
  readonly updatedAt: string | null;
  /** Sent back when saving, so nobody overwrites changes that they haven't seen. */
  readonly version: string;
}

export interface ProductFilter {
  /** A part of the name or of a SKU. */
  readonly search?: string;
  readonly categoryId?: string;
  readonly brandId?: string;
  readonly status?: ProductStatus;
  readonly page: number;
}
