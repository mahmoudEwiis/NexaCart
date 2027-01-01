import { EmployeeSummary } from '../../../core/employees/employee.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';

export interface EmployeeStatus {
  readonly label: TranslationKey;
  readonly severity: 'success' | 'warn' | 'danger';
}

/** Whether somebody can sign in, or still has to choose a password. */
export function statusOf({ isActive, isInvited }: EmployeeSummary): EmployeeStatus {
  if (!isActive) {
    return { label: 'customers.inactive', severity: 'danger' };
  }
  return isInvited
    ? { label: 'employees.invited', severity: 'warn' }
    : { label: 'customers.active', severity: 'success' };
}
