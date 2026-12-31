import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from '../api/services/api.service';
import { DashboardFigures, Period } from './dashboard.models';

@Injectable({ providedIn: 'root' })
export class DashboardService {
  private readonly api = inject(ApiService);

  /** The numbers of the last days, today included. */
  get(days: Period): Observable<DashboardFigures> {
    return this.api.get(['admin', 'dashboard'], { days });
  }
}
