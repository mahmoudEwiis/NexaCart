import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { AdminReview, AdminReviewFilter } from './review.models';

/** Decides which reviews are in the store. */
@Injectable({ providedIn: 'root' })
export class AdminReviewService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find(filter: AdminReviewFilter): Observable<PagedResult<AdminReview>> {
    return this.api.get(['admin', 'reviews'], { ...filter });
  }

  approve({ id, version }: AdminReview): Observable<AdminReview> {
    return this.api.post(['admin', 'reviews', id, 'approve'], { version });
  }

  /** Also takes an approved review out of the store. */
  reject({ id, version }: AdminReview, answer: string | null): Observable<AdminReview> {
    return this.api.post(['admin', 'reviews', id, 'reject'], { answer, version });
  }
}
