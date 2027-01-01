import { scaleOf } from './scale';

describe('scaleOf', () => {
  it.each([
    [
      [0, 90, 260],
      [0, 100, 200, 300],
    ],
    [
      [1200, 4000],
      [0, 2000, 4000],
    ],
    [
      [-60, 160],
      [-100, 0, 100, 200],
    ],
    [[-50], [-60, -40, -20, 0]],
    [
      [0, 0],
      [0, 1],
    ],
  ])('makes round steps for %j', (values, ticks) => {
    const scale = scaleOf(values);

    expect(scale.ticks.map((tick) => tick + 0)).toEqual(ticks);
    expect([scale.low + 0, scale.high + 0]).toEqual([ticks[0], ticks[ticks.length - 1]]);
  });

  it('never counts half a piece', () => {
    expect(scaleOf([0, 1]).ticks).toEqual([0, 0.5, 1]);
    expect(scaleOf([0, 1], 1).ticks).toEqual([0, 1]);
  });
});
