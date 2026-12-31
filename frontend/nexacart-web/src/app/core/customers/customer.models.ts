/** The same limit as CustomerRules in the API. */
export const REASON_MAX_LENGTH = 500;

export interface CustomerFilter {
  /** A part of the name, the email or the phone number. */
  readonly search?: string;
  readonly isActive?: boolean;
  readonly page: number;
}

export interface CustomerSummary {
  readonly id: number;
  readonly fullName: string;
  readonly email: string;
  readonly phoneNumber: string | null;
  /** Whether the customer can sign in. */
  readonly isActive: boolean;
  readonly orderCount: number;
  readonly createdAt: string;
}

export interface Customer {
  readonly customer: CustomerSummary;
  readonly emailConfirmed: boolean;
  readonly language: 'en' | 'ar';
  /** Employees can buy too, but their accounts aren't managed here. */
  readonly isEmployee: boolean;
  readonly cancelledCount: number;
  /** Orders that the customer didn't take. */
  readonly returnedCount: number;
  /** Without what the store gave back. */
  readonly paidTotal: number;
  /** Why the customer can't sign in. Null for an active account. */
  readonly deactivation: {
    readonly reason: string | null;
    readonly userName: string | null;
    readonly createdAt: string;
  } | null;
}
