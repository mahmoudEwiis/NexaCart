import { ProductVariant } from '../../../../core/catalog/product.models';
import { VariantsForm } from './variants-form';

const COLOR = 'color';
const SIZE = 'size';

const saved = (id: string, color: string, size: string): ProductVariant => ({
  id,
  sku: `S-${id}`,
  price: 100 + Number(id),
  compareAtPrice: null,
  isActive: true,
  attributes: [
    { attributeId: COLOR, value: color, valueAr: null },
    { attributeId: SIZE, value: size, valueAr: null },
  ],
});

describe('VariantsForm', () => {
  let form: VariantsForm;

  beforeEach(() => (form = new VariantsForm()));

  const name = (choice: number, value: number, text: string) =>
    form.choices.at(choice).controls.values.at(value).controls.value.setValue(text);
  const combinations = () =>
    form.read().map((variant) => variant.attributes.map(({ value }) => value).join('/'));

  it('starts with one variant without attributes', () => {
    form.variants.at(0).patchValue({ sku: 'MUG', price: '49.5' });

    expect(form.read()).toEqual([
      { id: null, sku: 'MUG', price: 49.5, compareAtPrice: null, isActive: true, attributes: [] },
    ]);
  });

  it('gives back the variants that it was filled with', () => {
    const variants = [saved('1', 'Black', 'M'), saved('2', 'Black', 'L'), saved('3', 'White', 'M')];
    form.fill(variants);

    expect(form.read()).toEqual(variants);
    expect(form.missing()).toHaveLength(1);
  });

  it('makes every combination, with the price of the first variant', () => {
    form.variants.at(0).patchValue({ price: '250' });
    form.addChoice(COLOR);
    name(0, 0, 'Black');
    form.addValue(form.choices.at(0));
    name(0, 1, 'White');
    form.addChoice(SIZE);
    name(1, 0, 'M');
    form.addValue(form.choices.at(1));
    name(1, 1, 'L');

    expect(combinations()).toEqual(['Black/M', 'Black/L', 'White/M', 'White/L']);
    expect(form.read().every((variant) => variant.price === 250)).toBe(true);
  });

  it('spells a value the same in all its variants', () => {
    form.fill([saved('1', 'Black', 'M'), saved('2', 'Black', 'L')]);
    name(0, 0, ' Dark black ');

    expect(combinations()).toEqual(['Dark black/M', 'Dark black/L']);
  });

  it('adds only the variants of a new value, and not those that were removed', () => {
    form.fill([saved('1', 'Black', 'M'), saved('2', 'Black', 'L'), saved('3', 'White', 'M')]);
    form.addValue(form.choices.at(0));
    name(0, 2, 'Red');

    expect(combinations()).toEqual(['Black/M', 'Black/L', 'White/M', 'Red/M', 'Red/L']);
    form.addMissing();
    expect(combinations()).toContain('White/L');
  });

  it('keeps the variants in the order of the values', () => {
    form.fill([saved('1', 'Black', 'M'), saved('2', 'Black', 'S')]);
    form.moveValueUp(form.choices.at(1), 1);

    expect(form.read().map((variant) => variant.id)).toEqual(['2', '1']);
  });

  it('joins the variants that only differed in a removed choice', () => {
    form.fill([saved('1', 'Black', 'M'), saved('2', 'Black', 'L'), saved('3', 'White', 'M')]);
    form.removeChoice(1);

    expect(form.read().map((variant) => variant.id)).toEqual(['1', '3']);
    expect(combinations()).toEqual(['Black', 'White']);
  });

  it('never ends up without variants', () => {
    form.fill([saved('1', 'Black', 'M'), saved('2', 'White', 'M')]);
    form.addValue(form.choices.at(1));
    form.removeVariant(1);
    form.removeValue(form.choices.at(1), 0);

    expect(form.variants.length).toBeGreaterThan(0);
    form.removeChoice(0);
    form.removeChoice(0);
    expect(form.read()).toHaveLength(1);
    expect(form.read()[0].attributes).toEqual([]);
  });

  it('stops at 100 variants', () => {
    form.addChoice(COLOR);
    form.addChoice(SIZE);
    for (let i = 1; i < 10; i++) {
      form.addValue(form.choices.at(0));
      form.addValue(form.choices.at(1));
    }
    expect(form.variants.length).toBe(100);

    expect(form.addValue(form.choices.at(0))).toBe(false);
    expect(form.variants.length).toBe(100);
  });

  it('suggests SKUs from the name and the values, until the user writes one', () => {
    form.addChoice(COLOR);
    form.suggestSkus('Cotton T-shirt');
    expect(form.read()[0].sku).toBe('');

    name(0, 0, 'Light blue');
    form.suggestSkus('Cotton T-shirt');
    expect(form.read()[0].sku).toBe('COTTON-T-SHIRT-LIGHT-BLUE');
    form.suggestSkus('Shirt');
    expect(form.read()[0].sku).toBe('SHIRT-LIGHT-BLUE');

    form.variants.at(0).controls.sku.setValue('MINE');
    form.suggestSkus('Cotton T-shirt');
    expect(form.read()[0].sku).toBe('MINE');
  });

  it('keeps suggested SKUs within the limit and still different', () => {
    form.addChoice(COLOR);
    name(0, 0, 'Black');
    form.suggestSkus('A very long name for a product that nobody would ever read');

    expect(form.read()[0].sku).toMatch(/-BLACK$/);
    expect(form.read()[0].sku.length).toBeLessThanOrEqual(50);
    expect(form.variants.at(0).controls.sku.valid).toBe(true);
  });

  it('finds values and SKUs that are used twice, until one of them changes', () => {
    form.fill([saved('1', 'Black', 'M'), saved('2', 'White', 'M')]);
    name(0, 1, 'black');
    form.variants.at(1).controls.sku.setValue('s-1');
    form.checkDuplicates();
    expect(form.variants.at(0).controls.sku.hasError('duplicate')).toBe(true);

    name(0, 0, 'Red');
    form.variants.at(0).controls.sku.setValue('S-9');
    form.checkDuplicates();
    expect(form.choices.valid && form.variants.valid).toBe(true);
  });

  it('only accepts an old price above the price', () => {
    const { price, compareAtPrice } = form.variants.at(0).controls;
    price.setValue('100');
    compareAtPrice.setValue('100');
    expect(compareAtPrice.hasError('compare_price')).toBe(true);

    price.setValue('80');
    expect(compareAtPrice.valid).toBe(true);
    price.setValue('0');
    expect(price.hasError('price')).toBe(true);
  });
});
