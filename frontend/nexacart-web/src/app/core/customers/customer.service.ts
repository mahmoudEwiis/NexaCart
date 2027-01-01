import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { Customer, CustomerCounts, CustomerFilter, CustomerSummary } from './customer.models';

/** The accounts of customers, for employees. */
@Injectable({ providedIn: 'root' })
export class CustomerService {
  private readonly api = inject(ApiService);

  /** The newest first, unless the filter asks for another order. */
  find(filter: CustomerFilter): Observable<PagedResult<CustomerSummary>> {
    return this.api.get(['admin', 'customers'], { ...filter });
  }

  count(search?: string): Observable<CustomerCounts> {
    return this.api.get(['admin', 'customers', 'counts'], { search });
  }

  get(id: string): Observable<Customer> {
    return this.api.get(['admin', 'customers', id]);
  }

  activate(id: string): Observable<Customer> {
    return this.api.patch(['admin', 'customers', id, 'status'], { isActive: true });
  }

  /** Signs the customer out everywhere. Only employees read the reason. */
  deactivate(id: string, reason: string): Observable<Customer> {
    return this.api.patch(['admin', 'customers', id, 'status'], { isActive: false, reason });
  }
}
