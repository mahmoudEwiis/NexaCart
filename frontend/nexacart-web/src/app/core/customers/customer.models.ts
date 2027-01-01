import { AccountDeactivation } from '../auth/models/auth.models';

/** Who comes first in the list. */
export type CustomerSort = 'Newest' | 'HighestPaid' | 'LastOrder';

export interface CustomerFilter {
  /** A part of the name, the email or the phone number. */
  readonly search?: string;
  readonly isActive?: boolean;
  readonly sort?: CustomerSort;
  readonly page: number;
}

export interface CustomerCounts {
  readonly active: number;
  readonly inactive: number;
}

export interface CustomerSummary {
  readonly id: string;
  readonly fullName: string;
  readonly email: string;
  readonly phoneNumber: string | null;
  /** Whether the customer can sign in. */
  readonly isActive: boolean;
  /** Employees can buy too, but their accounts aren't managed here. */
  readonly isEmployee: boolean;
  /** Also the cancelled ones. */
  readonly orderCount: number;
  /** Without what the store gave back. */
  readonly paidTotal: number;
  /** Null without orders. */
  readonly lastOrderAt: string | null;
  readonly createdAt: string;
}

export interface Customer {
  readonly customer: CustomerSummary;
  readonly emailConfirmed: boolean;
  readonly language: 'en' | 'ar';
  readonly cancelledCount: number;
  /** Orders that the customer didn't take. */
  readonly returnedCount: number;
  /** Why the customer can't sign in. Null for an active account. */
  readonly deactivation: AccountDeactivation | null;
}
