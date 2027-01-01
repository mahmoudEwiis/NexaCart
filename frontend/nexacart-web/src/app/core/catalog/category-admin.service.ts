import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { Category, CategoryDetails } from './catalog.models';

/** Manages the categories. Needs categories.manage. */
@Injectable({ providedIn: 'root' })
export class CategoryAdminService {
  private readonly api = inject(ApiService);

  /** One flat list in display order, with the hidden ones. */
  getAll(): Observable<readonly Category[]> {
    return this.api.get(['admin', 'categories']);
  }

  get(id: string): Observable<Category> {
    return this.api.get(['admin', 'categories', id]);
  }

  /** Adds a category, or replaces the details of the one with this id. */
  save(details: CategoryDetails, id: string | null): Observable<Category> {
    return id === null
      ? this.api.post(['admin', 'categories'], details)
      : this.api.put(['admin', 'categories', id], details);
  }

  setImage(id: string, file: File): Observable<Category> {
    return this.api.upload('PUT', ['admin', 'categories', id, 'image'], file);
  }

  removeImage(id: string): Observable<Category> {
    return this.api.delete(['admin', 'categories', id, 'image']);
  }

  delete(id: string): Observable<void> {
    return this.api.delete(['admin', 'categories', id]);
  }
}
