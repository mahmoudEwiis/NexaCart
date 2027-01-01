import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import {
  Employee,
  EmployeeCounts,
  EmployeeFilter,
  EmployeeSummary,
  Invitation,
} from './employee.models';

/** The people who work in the store. */
@Injectable({ providedIn: 'root' })
export class EmployeeService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find(filter: EmployeeFilter): Observable<PagedResult<EmployeeSummary>> {
    return this.api.get(['admin', 'users'], { ...filter });
  }

  count(filter: Pick<EmployeeFilter, 'search' | 'roleId'>): Observable<EmployeeCounts> {
    return this.api.get(['admin', 'users', 'counts'], { ...filter });
  }

  get(id: string): Observable<Employee> {
    return this.api.get(['admin', 'users', id]);
  }

  /** Adds an employee, who gets an email with a link to choose a password. */
  invite(invitation: Invitation): Observable<Employee> {
    return this.api.post(['admin', 'users'], invitation);
  }

  resendInvitation(id: string): Observable<void> {
    return this.api.post(['admin', 'users', id, 'invitation']);
  }

  /** Replaces all roles, unless somebody else changed the ones that the user saw. */
  setRoles({ id, roles }: EmployeeSummary, roleIds: readonly string[]): Observable<Employee> {
    return this.api.put(['admin', 'users', id, 'roles'], {
      roleIds,
      seenRoleIds: roles.map((role) => role.id),
    });
  }

  activate(id: string): Observable<Employee> {
    return this.api.patch(['admin', 'users', id, 'status'], { isActive: true });
  }

  /** Signs the employee out everywhere. */
  deactivate(id: string, reason: string): Observable<Employee> {
    return this.api.patch(['admin', 'users', id, 'status'], { isActive: false, reason });
  }
}
