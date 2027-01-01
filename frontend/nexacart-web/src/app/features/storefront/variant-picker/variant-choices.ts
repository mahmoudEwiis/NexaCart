import { StoreVariant, VariantAttribute } from '../../../core/catalog/store.models';

export interface VariantOption {
  readonly value: VariantAttribute;
  readonly selected: boolean;
  /** Whether a variant has it together with the other values that are selected. */
  readonly fits: boolean;
  /** Whether choosing it leads to a variant that is out of stock. */
  readonly soldOut: boolean;
}

/** One attribute, such as Color, with its values. */
export interface VariantChoice {
  readonly attribute: VariantAttribute;
  readonly options: readonly VariantOption[];
}

const valueOf = (variant: StoreVariant, attributeId: string): string | undefined =>
  variant.attributes.find((attribute) => attribute.attributeId === attributeId)?.value;

/** How many values, besides this attribute's, are the same in both variants. */
const likeness = (one: StoreVariant, other: StoreVariant, exceptId: string): number =>
  one.attributes.filter(
    ({ attributeId, value }) => attributeId !== exceptId && valueOf(other, attributeId) === value,
  ).length;

/** What there is to choose between. An attribute with one value isn't a choice, but customers still want to see it. */
export function choicesOf(
  variants: readonly StoreVariant[],
  selected: StoreVariant,
): readonly VariantChoice[] {
  return selected.attributes.map((attribute) => {
    const { attributeId } = attribute;
    const values = new Map<string, VariantAttribute>();
    for (const variant of variants) {
      const value = variant.attributes.find((other) => other.attributeId === attributeId);
      if (value && !values.has(value.value)) {
        values.set(value.value, value);
      }
    }
    return {
      attribute,
      options: [...values.values()].map((value) => ({
        value,
        selected: value.value === attribute.value,
        fits: variants.some(
          (variant) =>
            valueOf(variant, attributeId) === value.value &&
            likeness(selected, variant, attributeId) === selected.attributes.length - 1,
        ),
        soldOut: choose(variants, selected, value).stock === 'OutOfStock',
      })),
    };
  });
}

/** The variant with this value that keeps the most of the other choices, so there is always a variant to buy. */
export function choose(
  variants: readonly StoreVariant[],
  selected: StoreVariant,
  { attributeId, value }: Pick<VariantAttribute, 'attributeId' | 'value'>,
): StoreVariant {
  return variants
    .filter((variant) => valueOf(variant, attributeId) === value)
    .reduce((best, variant) =>
      likeness(selected, variant, attributeId) > likeness(selected, best, attributeId)
        ? variant
        : best,
    );
}
