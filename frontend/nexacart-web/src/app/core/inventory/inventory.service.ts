import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import {
  InventoryFilter,
  InventoryItem,
  StockActivity,
  StockAdjustment,
  StockChange,
  StockChangeFilter,
} from './inventory.models';

/** Shows employees the stock and lets them correct it. */
@Injectable({ providedIn: 'root' })
export class InventoryService {
  private readonly api = inject(ApiService);

  /** Those of the newest products first. */
  find(filter: InventoryFilter): Observable<PagedResult<InventoryItem>> {
    return this.api.get(['admin', 'inventory'], { ...filter });
  }

  /** What is for sale and is running out or has run out, the emptiest first. */
  findLow(page: number): Observable<PagedResult<InventoryItem>> {
    return this.api.get(['admin', 'inventory', 'low-stock'], { page });
  }

  /** The newest changes first. */
  history(filter: StockChangeFilter): Observable<PagedResult<StockChange>> {
    return this.api.get(['admin', 'inventory', 'transactions'], { ...filter });
  }

  /** What was added and removed on each of the last 30 days. */
  activity(productId: string): Observable<StockActivity> {
    return this.api.get(['admin', 'inventory', 'products', productId, 'activity']);
  }

  adjust(adjustment: StockAdjustment): Observable<InventoryItem> {
    return this.api.post(['admin', 'inventory', 'adjustments'], adjustment);
  }

  setThreshold(variantId: string, threshold: number): Observable<InventoryItem> {
    return this.api.put(['admin', 'inventory', variantId, 'low-stock-threshold'], { threshold });
  }
}
