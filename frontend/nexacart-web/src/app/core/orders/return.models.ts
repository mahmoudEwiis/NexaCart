import { AdminOrder } from './admin-order.models';

export const RETURN_REASONS = [
  'Damaged',
  'WrongItem',
  'NotAsDescribed',
  'ChangedMind',
  'Other',
] as const;
export type ReturnReason = (typeof RETURN_REASONS)[number];

export const RETURN_STATUSES = [
  'Requested',
  'Approved',
  'Received',
  'Rejected',
  'Cancelled',
] as const;
export type ReturnStatus = (typeof RETURN_STATUSES)[number];

/** The same limits as ReturnRules in the API. */
export const COMMENT_MAX_LENGTH = 1000;
export const ANSWER_MAX_LENGTH = 500;

export interface ReturnItem {
  readonly id: number;
  readonly orderItemId: number;
  readonly sku: string;
  readonly productName: string;
  readonly productNameAr: string | null;
  readonly variantDescription: string | null;
  readonly variantDescriptionAr: string | null;
  readonly quantity: number;
  /** What the customer paid for these pieces. */
  readonly value: number;
  /** How many can be sold again. Null until they arrive. */
  readonly restockedQuantity: number | null;
}

/** What a customer gives back after a delivery. */
export interface ReturnRequest {
  readonly id: number;
  readonly orderId: number;
  readonly orderNumber: string;
  readonly status: ReturnStatus;
  readonly reason: ReturnReason;
  readonly comment: string | null;
  /** What the store wrote to the customer. */
  readonly answer: string | null;
  readonly items: readonly ReturnItem[];
  readonly itemsValue: number;
  readonly refundedAmount: number;
  /** Whether the customer can still keep the items. */
  readonly canCancel: boolean;
  readonly createdAt: string;
}

export interface NewReturn {
  readonly orderId: number;
  readonly reason: ReturnReason;
  /** Needed for another reason than those in the list. */
  readonly comment: string | null;
  readonly items: readonly { readonly orderItemId: number; readonly quantity: number }[];
}

export interface AdminReturn {
  readonly return: ReturnRequest;
  readonly customer: AdminOrder['customer'];
  /** Goes back with every change, so nobody changes a return that they haven't seen. */
  readonly version: string;
}

export interface AdminReturnFilter {
  /** A part of the order's number, or of a name, email or phone number. */
  readonly search?: string;
  readonly status?: ReturnStatus;
  readonly page: number;
}
