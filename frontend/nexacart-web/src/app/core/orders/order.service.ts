import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { Order, OrderPreview, OrderRequest, OrderSummary } from './order.models';

/** The signed-in customer's orders. */
@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly api = inject(ApiService);

  /** What ordering the cart to this address would cost. */
  preview(addressId: number): Observable<OrderPreview> {
    return this.api.get(['orders', 'preview'], { addressId });
  }

  /** Orders everything in the cart. Sending the same key again returns the same order. */
  place(request: OrderRequest, key: string): Observable<Order> {
    return this.api.post(['orders'], request, { 'Idempotency-Key': key });
  }

  /** The newest first. */
  find(page: number): Observable<PagedResult<OrderSummary>> {
    return this.api.get(['orders', 'my-orders'], { page });
  }

  cancel(id: number, reason: string | null): Observable<Order> {
    return this.api.post(['orders', id, 'cancel'], { reason });
  }

  get(id: number): Observable<Order> {
    return this.api.get(['orders', id]);
  }
}
