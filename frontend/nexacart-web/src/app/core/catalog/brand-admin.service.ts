import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { Brand, CatalogDetails } from './catalog.models';

/** Manages the brands. Needs brands.manage. */
@Injectable({ providedIn: 'root' })
export class BrandAdminService {
  private readonly api = inject(ApiService);

  /** By name, with the hidden ones. */
  getAll(): Observable<readonly Brand[]> {
    return this.api.get(['admin', 'brands']);
  }

  get(id: number): Observable<Brand> {
    return this.api.get(['admin', 'brands', id]);
  }

  /** Adds a brand, or replaces the details of the one with this id. */
  save(details: CatalogDetails, id: number | null): Observable<Brand> {
    return id === null
      ? this.api.post(['admin', 'brands'], details)
      : this.api.put(['admin', 'brands', id], details);
  }

  setImage(id: number, file: File): Observable<Brand> {
    return this.api.upload('PUT', ['admin', 'brands', id, 'logo'], file);
  }

  removeImage(id: number): Observable<Brand> {
    return this.api.delete(['admin', 'brands', id, 'logo']);
  }

  delete(id: number): Observable<void> {
    return this.api.delete(['admin', 'brands', id]);
  }
}
