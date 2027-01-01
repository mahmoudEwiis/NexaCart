import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { Coupon, CouponDetails, CouponFilter, CouponSummary, CouponUsage } from './coupon.models';

/** Manages the coupons. Needs coupons.manage. */
@Injectable({ providedIn: 'root' })
export class CouponAdminService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find(filter: CouponFilter): Observable<PagedResult<CouponSummary>> {
    return this.api.get(['admin', 'coupons'], { ...filter });
  }

  get(id: string): Observable<Coupon> {
    return this.api.get(['admin', 'coupons', id]);
  }

  /** Adds a coupon, or replaces the details of the one with this id. */
  save(details: CouponDetails, id: string | null): Observable<Coupon> {
    return id === null
      ? this.api.post(['admin', 'coupons'], details)
      : this.api.put(['admin', 'coupons', id], details);
  }

  /** The latest first. Cancelled orders gave their use back, so they aren't there. */
  usages(id: string, page: number): Observable<PagedResult<CouponUsage>> {
    return this.api.get(['admin', 'coupons', id, 'usages'], { page });
  }
}
