import { ZONES } from './zones';

describe('zones', () => {
  it('have each of the 27 governorates once', () => {
    const ids = ZONES.flatMap(({ governorates }) => governorates).sort((a, b) => a - b);
    expect(ids).toEqual(Array.from({ length: 27 }, (_, index) => index + 1));
  });
});
