import { PagedResult } from '../api/models/api.models';
import { Permission } from '../auth/models/auth.models';
import { DailySales } from './dashboard.models';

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
/** The most rows that the API sends at once. Longer reports are for Excel. */
export const MAX_REPORT_ROWS = 1000;

export interface ReportColumn {
  /** In the language that was asked for. */
  readonly title: string;
  readonly type: 'Text' | 'Day' | 'Number' | 'Money';
}

export type ReportCell = string | number | null;

/** The numbers of a period, as on the dashboard. */
export interface PeriodSales {
  readonly from: string;
  readonly to: string;
  /** What arrived, less what went back. Can be less than nothing. */
  readonly revenue: number;
  readonly refunded: number;
  /** How many orders that money belongs to. */
  readonly refundedOrders: number;
  /** How many were placed. */
  readonly orders: number;
  /** Without cancelled, refused and unpaid online orders. Null when there are none. */
  readonly averageOrder: number | null;
}

export interface SalesComparison {
  readonly current: PeriodSales;
  /** As many days just before. */
  readonly previous: PeriodSales;
  /** Every day of the report, the oldest first. */
  readonly days: readonly DailySales[];
}

export interface Report {
  readonly title: string;
  /** Null when the report shows how it is now. */
  readonly from: string | null;
  readonly to: string | null;
  readonly columns: readonly ReportColumn[];
  readonly rows: PagedResult<readonly ReportCell[]>;
  /** What each row of this page is about: an ID or a day. Null when it no longer exists. */
  readonly keys: readonly (string | null)[];
  /** Of all pages. Null where adding up makes no sense. */
  readonly totals: readonly ReportCell[];
  /** Only in the report about sales. */
  readonly sales: SalesComparison | null;
}

/** The last 30 days when no days are given. */
export interface ReportFilter {
  readonly from?: string;
  readonly to?: string;
  readonly language: string;
}
