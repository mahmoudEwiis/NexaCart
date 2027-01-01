/** Days as date fields write them, such as 2026-12-31. Ignores what isn't a day, such as 2026-02-31. */
export function toDay(value: string | undefined): string | undefined {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return undefined;
  }
  const date = new Date(`${value}T00:00:00Z`);
  return !Number.isNaN(date.getTime()) && date.toISOString().startsWith(value) ? value : undefined;
}

/** Puts the days of a filter in order. */
export function toPeriod(
  first: string | undefined,
  last: string | undefined,
): { readonly from?: string; readonly to?: string } {
  const [from, to] = [toDay(first), toDay(last)];
  return from && to && from > to ? { from: to, to: from } : { from, to };
}

/** The day of a moment where the employee is. */
export function dayOf(moment: string | Date): string {
  const date = new Date(moment);
  return [
    String(date.getFullYear()).padStart(4, '0'),
    String(date.getMonth() + 1).padStart(2, '0'),
    String(date.getDate()).padStart(2, '0'),
  ].join('-');
}

/** The day in Egypt, which is the one that the numbers of the store follow. */
export function dayInEgypt(moment: Date): string {
  const parts = new Intl.DateTimeFormat('en', {
    timeZone: 'Africa/Cairo',
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(moment);
  return ['year', 'month', 'day']
    .map((type) => parts.find((part) => part.type === type)!.value)
    .join('-');
}

/** A moment of the last day of something that ends at this moment, which can be the first of the next day. */
export function lastDayBefore(end: string): string {
  return new Date(new Date(end).getTime() - 1).toISOString();
}

/** The start of a day where the employee is, or of a day after it. */
export function dateOf(day: string, daysLater = 0): Date {
  const [year, month, date] = day.split('-').map(Number);
  return new Date(year, month - 1, date + daysLater);
}

/** The same, as the API writes it. */
export function startOf(day: string, daysLater = 0): string {
  return dateOf(day, daysLater).toISOString();
}
