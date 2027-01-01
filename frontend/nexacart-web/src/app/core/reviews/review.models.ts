import { StoredImage } from '../catalog/catalog.models';
import { CatalogLink } from '../catalog/store.models';

export const MAX_RATING = 5;

/** The same limits as ReviewRules in the API. */
export const REVIEW_MAX_LENGTH = 1000;
export const REVIEW_ANSWER_MAX_LENGTH = 500;

export const REVIEW_STATUSES = ['Pending', 'Approved', 'Rejected'] as const;
export type ReviewStatus = (typeof REVIEW_STATUSES)[number];

/** What everybody can read. */
export interface Review {
  readonly id: string;
  /** Only the first name. */
  readonly authorName: string;
  readonly rating: number;
  readonly comment: string | null;
  readonly createdAt: string;
}

export interface OwnReview {
  readonly rating: number;
  readonly comment: string | null;
  readonly status: ReviewStatus;
  /** Why the store doesn't show it, if it said so. */
  readonly answer: string | null;
}

export interface MyReview {
  /** Whether the customer received the product. */
  readonly canReview: boolean;
  readonly review: OwnReview | null;
}

export interface ReviewText {
  readonly rating: number;
  readonly comment: string | null;
}

export interface AdminReview extends OwnReview {
  readonly id: string;
  readonly product: CatalogLink & { readonly image: StoredImage | null };
  readonly customerName: string;
  /** The last order that brought the customer the product. */
  readonly orderId: string | null;
  readonly createdAt: string;
  /** Goes back with every decision, so nobody approves words that they haven't read. */
  readonly version: string;
}

/** How many reviews have each status. */
export interface AdminReviewCounts {
  readonly pending: number;
  readonly approved: number;
  readonly rejected: number;
}

/** What came of a decision about many reviews. */
export interface ReviewsDecided {
  readonly changed: number;
  /** Changed, decided or deleted since the employee read them, so they stayed as they were. */
  readonly skipped: number;
}

export interface AdminReviewFilter {
  /** A part of the product's name, the customer's name or the comment. */
  readonly search?: string;
  readonly status?: ReviewStatus;
  readonly rating?: number;
  readonly page: number;
}
