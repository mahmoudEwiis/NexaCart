import { Language } from '../../i18n/services/i18n.service';

/** What an employee may do. Mirrors Permissions.cs in the API, which checks them again on every request. */
export type Permission =
  | 'dashboard.read'
  | 'products.read'
  | 'products.create'
  | 'products.update'
  | 'products.delete'
  | 'categories.manage'
  | 'brands.manage'
  | 'inventory.read'
  | 'inventory.adjust'
  | 'orders.read'
  | 'orders.update-status'
  | 'returns.manage'
  | 'payments.refund'
  | 'customers.read'
  | 'customers.manage'
  | 'coupons.manage'
  | 'reviews.manage'
  | 'reports.sales'
  | 'reports.products'
  | 'reports.inventory'
  | 'users.read'
  | 'users.manage'
  | 'roles.manage'
  | 'settings.manage'
  | 'audit.read';

export interface User {
  readonly id: number;
  readonly fullName: string;
  readonly email: string;
  readonly emailConfirmed: boolean;
  readonly phoneNumber: string | null;
  /** For the emails we send. The language of the screens is chosen per device. */
  readonly language: Language;
  readonly roles: readonly string[];
  readonly permissions: readonly Permission[];
}

export interface LoginResponse {
  readonly accessToken: string;
  readonly user: User;
}

export interface Credentials {
  readonly email: string;
  readonly password: string;
}

export interface Registration extends Credentials {
  readonly fullName: string;
  readonly phoneNumber: string;
}

export interface ProfileChanges {
  readonly fullName: string;
  readonly phoneNumber: string;
  readonly language: Language;
}

export interface PasswordChange {
  readonly currentPassword: string;
  readonly newPassword: string;
}

/** A device where the user is signed in. */
export interface Device {
  readonly id: string;
  readonly userAgent: string | null;
  readonly lastUsedAt: string;
  readonly isCurrent: boolean;
}

/** The values that an emailed link carries. */
export interface LinkToken {
  readonly userId: number;
  readonly token: string;
}

/** The same limit as AccountStatusRequestValidator in the API. */
export const REASON_MAX_LENGTH = 500;

/** Why somebody can't sign in. Only employees see it. */
export interface AccountDeactivation {
  readonly reason: string | null;
  /** Null when the system did it. */
  readonly userName: string | null;
  readonly createdAt: string;
}
