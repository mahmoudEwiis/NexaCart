import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService, DownloadedFile } from '../api/services/api.service';
import { Report, ReportFilter, ReportType } from './report.models';

@Injectable({ providedIn: 'root' })
export class ReportService {
  private readonly api = inject(ApiService);

  get(
    type: ReportType,
    filter: ReportFilter & { readonly page: number; readonly pageSize?: number },
  ): Observable<Report> {
    return this.api.get(['admin', 'reports', type], { ...filter });
  }

  /** An Excel file with the rows of all pages. */
  export(type: ReportType, filter: ReportFilter): Observable<DownloadedFile> {
    return this.api.download(['admin', 'reports', type, 'excel'], { ...filter });
  }
}
