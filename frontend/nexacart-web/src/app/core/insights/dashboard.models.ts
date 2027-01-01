import { AdminOrderSummary } from '../orders/admin-order.models';

/** The same choices as DashboardQueryValidator in the API. */
export const PERIODS = [7, 30, 90] as const;
export type Period = (typeof PERIODS)[number];

/** Days are written as 2027-01-31, and are those of Egypt. Amounts are in Egyptian pounds. */
export interface DailySales {
  readonly day: string;
  readonly paid: number;
  readonly refunded: number;
  /** Less than nothing on a day when more went back than arrived. */
  readonly revenue: number;
  /** How many were placed. */
  readonly orders: number;
}

export interface SoldProduct {
  readonly product: { readonly id: string; readonly name: string; readonly nameAr: string | null };
  readonly quantity: number;
}

/** A part is null when the employee may not see it. */
export interface DashboardFigures {
  readonly from: string;
  /** Today. */
  readonly to: string;
  readonly sales: {
    readonly revenue: number;
    readonly paid: number;
    readonly refunded: number;
    /** Of as many days just before. */
    readonly previousRevenue: number;
    /** Every day, the oldest first. */
    readonly days: readonly DailySales[];
  } | null;
  /** The orders that were placed in these days, by what became of them. */
  readonly orders: {
    readonly placed: number;
    readonly completed: number;
    readonly cancelled: number;
    readonly returned: number;
    /** Those of any time. */
    readonly pending: number;
  } | null;
  readonly recentOrders: readonly AdminOrderSummary[] | null;
  readonly customers: { readonly total: number; readonly new: number } | null;
  readonly activeProducts: number | null;
  readonly stock: { readonly low: number; readonly out: number } | null;
  /** The best first. */
  readonly topProducts: readonly SoldProduct[] | null;
}
