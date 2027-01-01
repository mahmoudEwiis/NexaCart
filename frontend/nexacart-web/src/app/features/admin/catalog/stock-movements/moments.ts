import { dateOf, dayOf } from '../../../../shared/forms/days';

/** Such as 31 December. The year is only there when it isn't this one. */
export function shortDay(moment: string, locale: string, now = new Date()): string {
  const date = new Date(moment);
  return new Intl.DateTimeFormat(locale, {
    day: 'numeric',
    month: 'long',
    year: date.getFullYear() === now.getFullYear() ? undefined : 'numeric',
  }).format(date);
}

/** Today, yesterday, or the day of the week. */
export function dayName(moment: string, locale: string, now = new Date()): string {
  const date = new Date(moment);
  const daysAgo = [0, 1].find((days) => dayOf(date) === dayOf(dateOf(dayOf(now), -days)));
  return daysAgo === undefined
    ? new Intl.DateTimeFormat(locale, { weekday: 'long' }).format(date)
    : // Without the minus, zero would be read as in the past.
      new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }).format(0 - daysAgo, 'day');
}

export function timeOf(moment: string, locale: string): string {
  return new Intl.DateTimeFormat(locale, { timeStyle: 'short' }).format(new Date(moment));
}
