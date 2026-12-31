import { PagedResult } from '../api/models/api.models';
import { Permission } from '../auth/models/auth.models';

/** Every report, with the permissions that it needs. An employee needs all of them, as in the API. */
export const REPORTS = {
  sales: ['reports.sales'],
  orders: ['reports.sales'],
  products: ['reports.products'],
  customers: ['reports.sales', 'customers.read'],
  coupons: ['reports.sales'],
  inventory: ['reports.inventory'],
} as const satisfies Readonly<Record<string, readonly Permission[]>>;
export type ReportType = keyof typeof REPORTS;

/** The same limit as ReportQueryValidator in the API. */
export const MAX_REPORT_DAYS = 366;
export const FIRST_REPORT_DAY = '2000-01-01';

export interface ReportColumn {
  /** In the language that was asked for. */
  readonly title: string;
  readonly type: 'Text' | 'Day' | 'Number' | 'Money';
}

export type ReportCell = string | number | null;

export interface Report {
  readonly title: string;
  /** Null when the report shows how it is now. */
  readonly from: string | null;
  readonly to: string | null;
  readonly columns: readonly ReportColumn[];
  readonly rows: PagedResult<readonly ReportCell[]>;
  /** Of all pages. Null where adding up makes no sense. */
  readonly totals: readonly ReportCell[];
}

/** The last 30 days when no days are given. */
export interface ReportFilter {
  readonly from?: string;
  readonly to?: string;
  readonly language: string;
}
