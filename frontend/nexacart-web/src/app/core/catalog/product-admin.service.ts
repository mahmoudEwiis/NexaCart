import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiQuery, ApiService } from '../api/services/api.service';
import {
  Product,
  ProductDetails,
  ProductFilter,
  ProductImage,
  ProductStatus,
  ProductSummary,
} from './product.models';

const FLAGS: Readonly<Record<ProductStatus, ApiQuery>> = {
  draft: { isActive: true, isPublished: false },
  published: { isActive: true, isPublished: true },
  archived: { isActive: false },
};

/** Manages the products. Every method that changes the images returns all of them, in display order. */
@Injectable({ providedIn: 'root' })
export class ProductAdminService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find({ status, ...filter }: ProductFilter): Observable<PagedResult<ProductSummary>> {
    return this.api.get(['admin', 'products'], { ...filter, ...(status && FLAGS[status]) });
  }

  get(id: number): Observable<Product> {
    return this.api.get(['admin', 'products', id]);
  }

  add(details: ProductDetails): Observable<Product> {
    return this.api.post(['admin', 'products'], details);
  }

  /** Refused when someone else saved the product since this version. */
  update(id: number, version: string, details: ProductDetails): Observable<Product> {
    return this.api.put(['admin', 'products', id], { ...details, version });
  }

  delete(id: number): Observable<void> {
    return this.api.delete(['admin', 'products', id]);
  }

  addImage(id: number, file: File): Observable<readonly ProductImage[]> {
    return this.api.upload('POST', ['admin', 'products', id, 'images'], file);
  }

  setPrimaryImage(id: number, imageId: number): Observable<readonly ProductImage[]> {
    return this.api.put(['admin', 'products', id, 'images', imageId, 'primary']);
  }

  /** Takes the ids of all the images. */
  arrangeImages(id: number, imageIds: readonly number[]): Observable<readonly ProductImage[]> {
    return this.api.put(['admin', 'products', id, 'images', 'order'], { imageIds });
  }

  deleteImage(id: number, imageId: number): Observable<readonly ProductImage[]> {
    return this.api.delete(['admin', 'products', id, 'images', imageId]);
  }
}
