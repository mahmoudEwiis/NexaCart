import { daysOf } from './periods';

describe('periods of reports', () => {
  const now = new Date('2027-03-15T10:00:00Z');

  it('end today or with a month', () => {
    expect(daysOf('week', now)).toEqual({ from: '2027-03-09', to: '2027-03-15' });
    expect(daysOf('month', now)).toEqual({ from: '2027-03-01', to: '2027-03-15' });
    expect(daysOf('last-month', now)).toEqual({ from: '2027-02-01', to: '2027-02-28' });
    expect(daysOf('30', now)).toEqual({});
  });

  it('follow the calendar of Egypt into another year', () => {
    // Already January there.
    const night = new Date('2026-12-31T22:30:00Z');
    expect(daysOf('week', night)).toEqual({ from: '2026-12-26', to: '2027-01-01' });
    expect(daysOf('last-month', night)).toEqual({ from: '2026-12-01', to: '2026-12-31' });
  });
});
