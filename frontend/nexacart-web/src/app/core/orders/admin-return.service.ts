import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { AdminReturn, AdminReturnCounts, AdminReturnFilter } from './return.models';

/** The returns of all customers, for employees. */
@Injectable({ providedIn: 'root' })
export class AdminReturnService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find(filter: AdminReturnFilter): Observable<PagedResult<AdminReturn>> {
    return this.api.get(['admin', 'returns'], { ...filter });
  }

  count(search?: string): Observable<AdminReturnCounts> {
    return this.api.get(['admin', 'returns', 'counts'], { search });
  }

  get(id: string): Observable<AdminReturn> {
    return this.api.get(['admin', 'returns', id]);
  }

  approve(id: string, version: string, answer: string | null): Observable<AdminReturn> {
    return this.api.post(['admin', 'returns', id, 'approve'], { answer, version });
  }

  reject(id: string, version: string, answer: string): Observable<AdminReturn> {
    return this.api.post(['admin', 'returns', id, 'reject'], { answer, version });
  }

  /** Records that the items arrived, and how many of each can be sold again. */
  receive(
    id: string,
    version: string,
    restock: readonly { readonly id: string; readonly quantity: number }[],
  ): Observable<AdminReturn> {
    return this.api.post(['admin', 'returns', id, 'receive'], { restock, version });
  }
}
