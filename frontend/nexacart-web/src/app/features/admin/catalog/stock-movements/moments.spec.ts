import { dayName, shortDay } from './moments';

const now = new Date(2027, 0, 1, 0, 30);
const at = (...parts: [number, number, number, number]) => new Date(...parts).toISOString();

describe('moments of the movements', () => {
  it('only names the year when it is another one', () => {
    expect(shortDay(at(2027, 0, 1, 0), 'en-GB', now)).toBe('1 January');
    expect(shortDay(at(2026, 11, 31, 23), 'en-GB', now)).toBe('31 December 2026');
  });

  it('counts days from midnight to midnight', () => {
    expect(dayName(at(2027, 0, 1, 0), 'en-GB', now)).toBe('today');
    expect(dayName(at(2026, 11, 31, 1), 'en-GB', now)).toBe('yesterday');
    expect(dayName(at(2026, 11, 30, 23), 'en-GB', now)).toBe('Wednesday');
    expect(dayName(at(2026, 11, 31, 1), 'ar-EG-u-nu-latn', now)).toBe('أمس');
  });
});
