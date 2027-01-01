import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { PagedResult } from '../api/models/api.models';
import { ApiService } from '../api/services/api.service';
import { AuditEntry, AuditFilter } from './audit.models';

/** What was recorded about sensitive actions. */
@Injectable({ providedIn: 'root' })
export class AuditService {
  private readonly api = inject(ApiService);

  /** The newest first. */
  find(filter: AuditFilter): Observable<PagedResult<AuditEntry>> {
    return this.api.get(['admin', 'audit-logs'], { ...filter });
  }
}
