/** The addresses of a stored image: a large one, and a small one for lists. */
export interface StoredImage {
  readonly url: string;
  readonly smallUrl: string;
}

/** What employees write about a category or a brand. */
export interface CatalogDetails {
  readonly name: string;
  readonly nameAr: string | null;
  /** Without one, the server makes it from the name, or keeps the one it has. */
  readonly slug: string | null;
  readonly description: string | null;
  readonly descriptionAr: string | null;
  readonly isActive: boolean;
}

export interface CategoryDetails extends CatalogDetails {
  /** Null at the top level. */
  readonly parentId: number | null;
  readonly displayOrder: number;
}

export interface Brand extends CatalogDetails {
  readonly id: number;
  readonly slug: string;
  readonly logo: StoredImage | null;
}

export interface Category extends CategoryDetails {
  readonly id: number;
  readonly slug: string;
  readonly image: StoredImage | null;
}
