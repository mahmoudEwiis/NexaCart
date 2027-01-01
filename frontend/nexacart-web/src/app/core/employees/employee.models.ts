import { AccountDeactivation, Permission } from '../auth/models/auth.models';
import { Language } from '../i18n/services/i18n.service';

/** The same limit as RoleRequestValidator in the API. */
export const ROLE_NAME_MAX_LENGTH = 50;

export interface RoleReference {
  readonly id: string;
  readonly name: string;
}

export interface Role extends RoleReference {
  /** It came with the store, so it can't be renamed or deleted. */
  readonly isBuiltIn: boolean;
  /** False for super admins, who can always do everything. */
  readonly canChange: boolean;
  readonly permissions: readonly Permission[];
  readonly employeeCount: number;
  /** Goes back with every change, so nobody changes a role that they haven't seen. */
  readonly version: string;
}

export interface RoleDetails {
  readonly name: string;
  readonly permissions: readonly Permission[];
}

export type EmployeeStatus = 'Active' | 'Invited' | 'Inactive';

/** How many employees have each status. */
export interface EmployeeCounts {
  readonly active: number;
  /** They still have to choose a password. */
  readonly invited: number;
  readonly inactive: number;
}

export interface EmployeeFilter {
  /** A part of the name, the email or the phone number. */
  readonly search?: string;
  readonly roleId?: string;
  readonly status?: EmployeeStatus;
  readonly page: number;
}

export interface EmployeeSummary {
  readonly id: string;
  readonly fullName: string;
  readonly email: string;
  readonly phoneNumber: string | null;
  /** Whether the employee can sign in. */
  readonly isActive: boolean;
  /** Whether the employee still has to choose a password. */
  readonly isInvited: boolean;
  readonly roles: readonly RoleReference[];
  /** About a quarter of an hour exact. Null for who never signed in. */
  readonly lastSeenAt: string | null;
  /** Whether the signed-in user may change this employee. */
  readonly canManage: boolean;
  readonly createdAt: string;
}

export interface Employee {
  readonly employee: EmployeeSummary;
  /** What all roles together allow. */
  readonly permissions: readonly Permission[];
  readonly deactivation: AccountDeactivation | null;
}

export interface Invitation {
  readonly fullName: string;
  readonly email: string;
  readonly phoneNumber: string;
  readonly language: Language;
  readonly roleIds: readonly string[];
}
