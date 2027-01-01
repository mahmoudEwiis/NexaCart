import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import {
  AdminOrder,
  AdminOrderCounts,
  AdminOrderCountsFilter,
  AdminOrderFilter,
  AdminOrderSummary,
  Refund,
  RefundRequest,
  StatusChange,
} from './admin-order.models';
import { OrderShipment } from './order.models';

/** The orders of all customers, for employees. */
@Injectable({ providedIn: 'root' })
export class AdminOrderService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find(filter: AdminOrderFilter): Observable<PagedResult<AdminOrderSummary>> {
    return this.api.get(['admin', 'orders'], { ...filter });
  }

  count(filter: AdminOrderCountsFilter): Observable<AdminOrderCounts> {
    return this.api.get(['admin', 'orders', 'counts'], { ...filter });
  }

  get(id: string): Observable<AdminOrder> {
    return this.api.get(['admin', 'orders', id]);
  }

  changeStatus(id: string, version: string, change: StatusChange): Observable<AdminOrder> {
    return this.api.patch(['admin', 'orders', id, 'status'], { ...change, version });
  }

  /** Corrects who brings an order that is on its way. */
  setShipment(id: string, version: string, shipment: OrderShipment): Observable<AdminOrder> {
    return this.api.put(['admin', 'orders', id, 'shipment'], { shipment, version });
  }

  /** Records that the store has the cash. */
  collectCash(id: string, version: string): Observable<AdminOrder> {
    return this.api.post(['admin', 'orders', id, 'cash-collection'], { version });
  }

  /** Gives money back, or records that somebody did. Sending the same key again doesn't refund twice. */
  refund(paymentId: string, request: RefundRequest, key: string): Observable<Refund> {
    return this.api.post(['admin', 'payments', paymentId, 'refunds'], request, {
      'Idempotency-Key': key,
    });
  }
}
