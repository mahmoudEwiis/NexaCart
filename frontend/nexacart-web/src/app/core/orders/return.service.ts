import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { NewReturn, ReturnRequest } from './return.models';

/** The signed-in customer's returns. */
@Injectable({ providedIn: 'root' })
export class ReturnService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find(orderId: string): Observable<PagedResult<ReturnRequest>> {
    return this.api.get(['returns'], { orderId, pageSize: 100 });
  }

  create(request: NewReturn): Observable<ReturnRequest> {
    return this.api.post(['returns'], request);
  }

  /** The customer keeps the items. */
  cancel(id: string): Observable<ReturnRequest> {
    return this.api.post(['returns', id, 'cancel']);
  }
}
