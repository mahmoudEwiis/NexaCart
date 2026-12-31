import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { AttributeDetails, ProductAttribute } from './product.models';

/** Manages what customers choose variants by. */
@Injectable({ providedIn: 'root' })
export class AttributeAdminService {
  private readonly api = inject(ApiService);

  /** By name. */
  getAll(): Observable<readonly ProductAttribute[]> {
    return this.api.get(['admin', 'product-attributes']);
  }

  /** Adds an attribute, or renames the one with this id in every product. */
  save(details: AttributeDetails, id: number | null): Observable<ProductAttribute> {
    return id === null
      ? this.api.post(['admin', 'product-attributes'], details)
      : this.api.put(['admin', 'product-attributes', id], details);
  }

  delete(id: number): Observable<void> {
    return this.api.delete(['admin', 'product-attributes', id]);
  }
}
