import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { Role, RoleDetails } from './employee.models';

/** The roles of employees and what they allow. */
@Injectable({ providedIn: 'root' })
export class RoleService {
  private readonly api = inject(ApiService);

  /** The ones that came with the store first. */
  getAll(): Observable<readonly Role[]> {
    return this.api.get(['admin', 'roles']);
  }

  get(id: number): Observable<Role> {
    return this.api.get(['admin', 'roles', id]);
  }

  /** Adds a role, or changes the one that is given. */
  save(details: RoleDetails, role: Role | null): Observable<Role> {
    return role === null
      ? this.api.post(['admin', 'roles'], details)
      : this.api.put(['admin', 'roles', role.id], { ...details, version: role.version });
  }

  /** Only for a role that nobody has. */
  delete(id: number): Observable<void> {
    return this.api.delete(['admin', 'roles', id]);
  }
}
