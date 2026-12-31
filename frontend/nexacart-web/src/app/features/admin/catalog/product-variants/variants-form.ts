import { AbstractControl, FormArray, FormControl, FormGroup, ValidatorFn } from '@angular/forms';
import {
  MAX_ATTRIBUTES,
  MAX_VARIANTS,
  ProductVariant,
} from '../../../../core/catalog/product.models';
import { maximumLength, notEmpty, price, sku } from '../../../../shared/forms/validators';

/** One answer to a choice, such as Black. */
export type ValueGroup = FormGroup<{
  value: FormControl<string>;
  valueAr: FormControl<string>;
}>;

/** An attribute that customers choose by, with its values in the order to show them. */
export type ChoiceGroup = FormGroup<{
  attributeId: FormControl<number>;
  values: FormArray<ValueGroup>;
}>;

export type VariantGroup = FormGroup<{
  id: FormControl<number | null>;
  /** One value of each choice, in the order of the choices. */
  values: FormControl<readonly ValueGroup[]>;
  sku: FormControl<string>;
  price: FormControl<string>;
  compareAtPrice: FormControl<string>;
  isActive: FormControl<boolean>;
}>;

const VALUE_MAX_LENGTH = 50;
const SKU_MAX_LENGTH = 50;

/**
 * The choices and variants of a product while they are edited. Each value is written once and the variants point to it,
 * so the same color can't be spelled in two ways.
 */
export class VariantsForm {
  /** No other item of the list has the same text in this field. */
  private readonly unique: ValidatorFn = (control: AbstractControl<string>) => {
    const item = control.parent as FormGroup | null;
    const list = item?.parent as FormArray<FormGroup> | null | undefined;
    const field = Object.keys(item?.controls ?? {}).find((key) => item!.controls[key] === control);
    const text = normalize(control.value);
    return text !== '' &&
      list?.controls.some(
        (other) => other !== item && normalize(other.controls[field!].value as string) === text,
      )
      ? { duplicate: true }
      : null;
  };

  readonly choices = new FormArray<ChoiceGroup>([]);
  /** The SKUs that nobody has changed yet. */
  private readonly suggested = new WeakMap<VariantGroup, string>();
  readonly variants = new FormArray<VariantGroup>([this.newVariant([])]);

  fill(saved: readonly ProductVariant[]): void {
    this.choices.clear();
    this.variants.clear();
    for (const { attributeId } of saved[0].attributes) {
      this.choices.push(this.newChoice(attributeId));
    }

    for (const variant of saved) {
      const values = this.choices.controls.map((choice) => {
        const { value, valueAr } = variant.attributes.find(
          (attribute) => attribute.attributeId === choice.getRawValue().attributeId,
        )!;
        const known = choice.controls.values.controls.find(
          (group) => group.getRawValue().value === value,
        );
        const group = known ?? this.newValue(value, valueAr ?? '');
        if (!known) {
          choice.controls.values.push(group);
        }
        return group;
      });
      const group = this.newVariant(values);
      group.patchValue({
        id: variant.id,
        sku: variant.sku,
        price: String(variant.price),
        compareAtPrice: String(variant.compareAtPrice ?? ''),
        isActive: variant.isActive,
      });
      this.variants.push(group);
    }
  }

  read(): readonly ProductVariant[] {
    return this.variants.controls.map((variant) => {
      const { values, price: amount, compareAtPrice, ...rest } = variant.getRawValue();
      return {
        ...rest,
        price: Number(amount),
        compareAtPrice: compareAtPrice === '' ? null : Number(compareAtPrice),
        attributes: values.map((group, index) => {
          const { value, valueAr } = group.getRawValue();
          return {
            attributeId: this.choices.at(index).getRawValue().attributeId,
            value: value.trim(),
            valueAr: valueAr.trim() || null,
          };
        }),
      };
    });
  }

  canAddChoice(): boolean {
    return this.choices.length < MAX_ATTRIBUTES;
  }

  /** The variants that exist all get the first value of the new choice. */
  addChoice(attributeId: number): void {
    const value = this.newValue();
    const choice = this.newChoice(attributeId);
    choice.controls.values.push(value);
    this.choices.push(choice);
    for (const variant of this.variants.controls) {
      variant.controls.values.setValue([...variant.controls.values.value, value]);
    }
    this.changed();
  }

  /** Variants that only differed in this choice become one. */
  removeChoice(index: number): void {
    this.choices.removeAt(index);
    const kept: VariantGroup[] = [];
    for (const variant of this.variants.controls) {
      const values = variant.controls.values.value.filter((_, place) => place !== index);
      if (!kept.some((other) => sameValues(other.controls.values.value, values))) {
        variant.controls.values.setValue(values);
        kept.push(variant);
      }
    }
    this.replaceVariants(kept);
  }

  /** Adds a value with its variants. False when there would be too many of them. */
  addValue(choice: ChoiceGroup): boolean {
    const value = this.newValue();
    const place = this.choices.controls.indexOf(choice);
    const added = this.combinations().length / choice.controls.values.length;
    if (this.variants.length + added > MAX_VARIANTS) {
      return false;
    }
    choice.controls.values.push(value);
    this.addVariants(this.combinations().filter((values) => values[place] === value));
    return true;
  }

  removeValue(choice: ChoiceGroup, index: number): void {
    const value = choice.controls.values.at(index);
    choice.controls.values.removeAt(index);
    this.replaceVariants(
      this.variants.controls.filter((variant) => !variant.controls.values.value.includes(value)),
    );
    if (this.variants.length === 0) {
      this.addMissing();
    }
  }

  moveValueUp(choice: ChoiceGroup, index: number): void {
    const values = choice.controls.values;
    const value = values.at(index);
    values.removeAt(index);
    values.insert(index - 1, value);
    this.sortVariants();
  }

  removeVariant(index: number): void {
    this.variants.removeAt(index);
    this.changed();
  }

  /** The combinations that were removed. */
  missing(): readonly (readonly ValueGroup[])[] {
    const existing = this.variants.controls.map((variant) => variant.controls.values.value);
    return this.combinations().filter(
      (values) => !existing.some((other) => sameValues(values, other)),
    );
  }

  addMissing(): void {
    this.addVariants(this.missing().slice(0, MAX_VARIANTS - this.variants.length));
  }

  copyFirstPrice(): void {
    const { price: amount, compareAtPrice } = this.variants.at(0).getRawValue();
    for (const variant of this.variants.controls) {
      variant.patchValue({ price: amount, compareAtPrice });
    }
    this.changed();
  }

  /**
   * Suggests a SKU, such as COTTON-SHIRT-BLACK-M, for the new variants. It follows the name and the values until the
   * user writes another one.
   */
  suggestSkus(productName: string): void {
    for (const variant of this.variants.controls) {
      const { controls } = variant;
      const current = controls.sku.value;
      const values = controls.values.value.map((group) => group.getRawValue().value);
      const parts = [productName, ...values].map(toSkuPart);
      if ((current === '' || current === this.suggested.get(variant)) && parts.every(Boolean)) {
        const end = parts.slice(1).join('-');
        // Shortens the name, because the values are what makes it unique.
        const start = parts[0].slice(0, Math.max(0, SKU_MAX_LENGTH - end.length - 1));
        const suggestion = [start.replace(/-$/, ''), end].filter(Boolean).join('-');
        this.suggested.set(variant, suggestion);
        if (suggestion !== current) {
          controls.sku.setValue(suggestion);
        }
      }
    }
  }

  /** Two fields decide together whether they are the same, so changing one has to check the others. */
  checkDuplicates(): void {
    const controls = [
      ...this.choices.controls.flatMap((choice) =>
        choice.controls.values.controls.map((group) => group.controls.value),
      ),
      ...this.variants.controls.map((variant) => variant.controls.sku),
    ];
    for (const control of controls) {
      // Keeps what the server said about a field that wasn't changed.
      if (control.valid || control.hasError('duplicate')) {
        control.updateValueAndValidity();
      }
    }
  }

  private combinations(): readonly (readonly ValueGroup[])[] {
    return this.choices.controls.reduce<readonly (readonly ValueGroup[])[]>(
      (all, choice) =>
        all.flatMap((values) => choice.controls.values.controls.map((value) => [...values, value])),
      [[]],
    );
  }

  private addVariants(combinations: readonly (readonly ValueGroup[])[]): void {
    const first = this.variants.length > 0 ? this.variants.at(0).getRawValue() : null;
    for (const values of combinations) {
      const variant = this.newVariant(values);
      if (first) {
        variant.patchValue({ price: first.price, compareAtPrice: first.compareAtPrice });
      }
      this.variants.push(variant);
    }
    this.sortVariants();
  }

  private sortVariants(): void {
    const order = this.combinations();
    const placeOf = (variant: VariantGroup) =>
      order.findIndex((values) => sameValues(values, variant.controls.values.value));
    this.replaceVariants(
      [...this.variants.controls].sort((one, other) => placeOf(one) - placeOf(other)),
    );
  }

  private replaceVariants(variants: readonly VariantGroup[]): void {
    this.variants.clear();
    for (const variant of variants) {
      this.variants.push(variant);
    }
    this.changed();
  }

  private changed(): void {
    this.variants.markAsDirty();
    this.checkDuplicates();
  }

  private newChoice(attributeId: number): ChoiceGroup {
    return new FormGroup({
      attributeId: new FormControl(attributeId, { nonNullable: true }),
      values: new FormArray<ValueGroup>([]),
    });
  }

  private newValue(value = '', valueAr = ''): ValueGroup {
    const length = maximumLength(VALUE_MAX_LENGTH);
    return new FormGroup({
      value: new FormControl(value, {
        nonNullable: true,
        validators: [notEmpty, length, this.unique],
      }),
      valueAr: new FormControl(valueAr, { nonNullable: true, validators: length }),
    });
  }

  private newVariant(values: readonly ValueGroup[]): VariantGroup {
    const amount = new FormControl('', { nonNullable: true, validators: [notEmpty, price] });
    const compareAtPrice = new FormControl('', {
      nonNullable: true,
      validators: [
        price,
        ({ value }) =>
          value !== '' && Number(value) <= Number(amount.value) ? { compare_price: true } : null,
      ],
    });
    // Lives as long as the two controls.
    amount.valueChanges.subscribe(() => compareAtPrice.updateValueAndValidity());

    return new FormGroup({
      id: new FormControl<number | null>(null),
      values: new FormControl(values, { nonNullable: true }),
      sku: new FormControl('', {
        nonNullable: true,
        validators: [notEmpty, maximumLength(SKU_MAX_LENGTH), sku, this.unique],
      }),
      price: amount,
      compareAtPrice,
      isActive: new FormControl(true, { nonNullable: true }),
    });
  }
}

const normalize = (text: string): string => text.trim().toLowerCase();

const sameValues = (one: readonly ValueGroup[], other: readonly ValueGroup[]): boolean =>
  one.length === other.length && one.every((value, index) => value === other[index]);

/** "T-shirt, blue" becomes "T-SHIRT-BLUE". Empty when nothing is in English. */
const toSkuPart = (text: string): string =>
  text
    .toUpperCase()
    .replace(/[^A-Z0-9]+/g, '-')
    .replace(/^-|-$/g, '');
