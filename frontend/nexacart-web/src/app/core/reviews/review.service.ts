import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { MyReview, Review, ReviewText } from './review.models';

/** The reviews of a product, and the one of the signed-in customer. */
@Injectable({ providedIn: 'root' })
export class ReviewService {
  private readonly api = inject(ApiService);

  /** The approved ones, the newest first. */
  find(productId: number, page: number): Observable<PagedResult<Review>> {
    return this.api.get(['products', productId, 'reviews'], { page, pageSize: 10 });
  }

  mine(productId: number): Observable<MyReview> {
    return this.api.get(['products', productId, 'reviews', 'mine']);
  }

  create(productId: number, review: ReviewText): Observable<MyReview> {
    return this.api.post(['products', productId, 'reviews'], review);
  }

  update(productId: number, review: ReviewText): Observable<MyReview> {
    return this.api.put(['products', productId, 'reviews', 'mine'], review);
  }

  delete(productId: number): Observable<void> {
    return this.api.delete(['products', productId, 'reviews', 'mine']);
  }
}
