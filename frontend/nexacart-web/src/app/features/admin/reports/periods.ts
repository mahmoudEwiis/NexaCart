import { dayInEgypt } from '../../../shared/forms/days';

/** The days that a report can have with one click. The names are parts of addresses. */
export const REPORT_PERIODS = ['week', '30', 'month', 'last-month'] as const;
export type ReportPeriod = (typeof REPORT_PERIODS)[number];

/** What the API shows when no days are given. */
export const DEFAULT_PERIOD: ReportPeriod = '30';

/** The first and the last day. They move on with the calendar, so an address can be kept. */
export function daysOf(
  period: ReportPeriod,
  now: Date,
): { readonly from?: string; readonly to?: string } {
  const today = dayInEgypt(now);
  const [year, month, day] = today.split('-').map(Number);
  const on = (ofMonth: number, ofDay: number) =>
    new Date(Date.UTC(year, ofMonth - 1, ofDay)).toISOString().slice(0, 10);
  switch (period) {
    case 'week':
      return { from: on(month, day - 6), to: today };
    case 'month':
      return { from: on(month, 1), to: today };
    case 'last-month':
      // Day 0 is the last one of the month before.
      return { from: on(month - 1, 1), to: on(month, 0) };
    default:
      return {};
  }
}
