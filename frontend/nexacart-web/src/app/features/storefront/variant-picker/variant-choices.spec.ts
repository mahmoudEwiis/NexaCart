import { StoreVariant } from '../../../core/catalog/store.models';
import { choicesOf, choose } from './variant-choices';

const variant = (id: string, color: string, size: string): StoreVariant => ({
  id,
  sku: `S-${id}`,
  price: 100,
  compareAtPrice: null,
  attributes: [
    { attributeId: '1', name: 'Color', nameAr: null, value: color, valueAr: null },
    { attributeId: '2', name: 'Size', nameAr: null, value: size, valueAr: null },
  ],
  stock: 'InStock',
  quantityLeft: null,
});

const blackM = variant('1', 'Black', 'M');
const blackL = variant('2', 'Black', 'L');
const whiteM = variant('3', 'White', 'M');
const variants = [blackM, blackL, whiteM];

describe('variant choices', () => {
  it('lists every value once, and marks the ones that would change another choice', () => {
    const summary = choicesOf(variants, blackL).map(({ attribute, options }) => [
      attribute.name,
      options.map(({ value, selected, fits }) => [value.value, selected, fits]),
    ]);

    expect(summary).toEqual([
      [
        'Color',
        [
          ['Black', true, true],
          ['White', false, false],
        ],
      ],
      [
        'Size',
        [
          ['M', false, true],
          ['L', true, true],
        ],
      ],
    ]);
  });

  it('marks the values that lead to a variant that is sold out', () => {
    const soldOut = { ...blackL, stock: 'OutOfStock' as const };
    const marked = (selected: StoreVariant) =>
      choicesOf([blackM, soldOut, whiteM], selected).flatMap(({ options }) =>
        options.filter((option) => option.soldOut).map((option) => option.value.value),
      );

    expect(marked(blackM)).toEqual(['L']);
    // Black with the other size is still there, but this keeps the size.
    expect(marked(soldOut)).toEqual(['Black', 'L']);
  });

  it('keeps the other choices when that variant exists', () => {
    expect(choose(variants, blackM, blackL.attributes[1])).toBe(blackL);
    expect(choose(variants, blackM, whiteM.attributes[0])).toBe(whiteM);
  });

  it('moves to a variant that exists when it does not', () => {
    expect(choose(variants, blackL, whiteM.attributes[0])).toBe(whiteM);
    expect(choose(variants, whiteM, blackL.attributes[1])).toBe(blackL);
  });

  it('has no choices for a simple product', () => {
    const simple = { ...blackM, attributes: [] };
    expect(choicesOf([simple], simple)).toEqual([]);
  });
});
