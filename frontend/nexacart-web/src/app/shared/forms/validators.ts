import { AbstractControl, ValidatorFn, Validators } from '@angular/forms';

/**
 * The same rules as UserRules.cs, CatalogRules.cs, ProductRules.cs, InventoryRules.cs, ShippingModels.cs,
 * StoreSettingsModels.cs and CouponModels.cs in the API, with the same codes, so a field shows one text whether the browser or the server
 * rejected it. Every rule except notEmpty accepts an empty value.
 */
const rule =
  (code: string, isValid: (value: string) => boolean): ValidatorFn =>
  (control: AbstractControl<string>) =>
    control.value === '' || isValid(control.value) ? null : { [code]: true };

const isWholeNumber = (value: string): boolean => /^\d{1,6}$/.test(value);

export const notEmpty: ValidatorFn = (control: AbstractControl<string>) =>
  control.value.trim() === '' ? { not_empty: true } : null;

/** For fields where several things are chosen. */
export const atLeastOne: ValidatorFn = (control: AbstractControl<readonly unknown[]>) =>
  control.value.length === 0 ? { choose_one: true } : null;

export const email = rule('email', (value) => /^[^\s@]+@[^\s@]+$/.test(value.trim()));

export const phoneNumber = rule('phone_number', (value) => /^(\+20|0)1[0125]\d{8}$/.test(value));

export const slug = rule('slug', (value) => /^[a-z0-9]+(-[a-z0-9]+)*$/.test(value));

export const displayOrder = rule('inclusive_between', (value) => /^\d{1,4}$/.test(value));

export const sku = rule('sku', (value) => /^[A-Za-z0-9]+([-._][A-Za-z0-9]+)*$/.test(value));

/** Up to 9,999,999.99. */
export const price = rule(
  'price',
  (value) => /^\d{1,7}(\.\d{1,2})?$/.test(value) && Number(value) > 0,
);

/** A limit for prices, so nothing is a valid lower one. */
export const amount = rule('amount', (value) => /^\d{1,7}(\.\d{1,2})?$/.test(value));

/** For one change. Catches a price or a barcode typed in the wrong field. */
export const stockQuantity = rule(
  'stock_quantity',
  (value) => isWholeNumber(value) && Number(value) >= 1 && Number(value) <= 100_000,
);

export const stockThreshold = rule(
  'stock_threshold',
  (value) => isWholeNumber(value) && Number(value) <= 100_000,
);

const between = (value: string, lowest: number, highest: number): boolean =>
  isWholeNumber(value) && Number(value) >= lowest && Number(value) <= highest;

/** Zero is a price here: delivery can be free. */
export const shippingPrice = rule(
  'shipping_price',
  (value) => /^\d{1,5}(\.\d{1,2})?$/.test(value) && Number(value) <= 10_000,
);

export const taxRate = rule(
  'tax_rate',
  (value) => /^\d{1,3}(\.\d{1,2})?$/.test(value) && Number(value) <= 100,
);

/** In minutes. */
export const paymentWindow = rule('payment_window', (value) => between(value, 5, 1440));

/** In days. */
export const returnWindow = rule('return_window', (value) => between(value, 0, 365));

export const couponCode = rule('coupon_code', (value) =>
  /^(?=.{3,30}$)[A-Za-z0-9]+([-_][A-Za-z0-9]+)*$/.test(value.trim()),
);

export const usageLimit = rule(
  'usage_limit',
  (value) => /^\d{1,7}$/.test(value) && Number(value) >= 1 && Number(value) <= 1_000_000,
);

const percentage = rule(
  'percentage',
  (value) => /^\d{1,3}(\.\d{1,2})?$/.test(value) && Number(value) > 0 && Number(value) <= 100,
);

const valueOf = (control: AbstractControl, sibling: string): string =>
  control.parent?.get(sibling)?.value ?? '';

/** A percentage or a price, by the type in another field of the group. */
export const discountValue =
  (typeField: string): ValidatorFn =>
  (control) =>
    (valueOf(control, typeField) === 'Percentage' ? percentage : price)(control);

/** For a day that ends a period. Another field of the group has its first day. */
export const notBefore =
  (firstField: string): ValidatorFn =>
  (control: AbstractControl<string>) =>
    control.value && control.value < valueOf(control, firstField) ? { period: true } : null;

/** For a number that is a part of the one in another field of the group. */
export const atMost =
  (totalField: string): ValidatorFn =>
  (control: AbstractControl<string>) => {
    const total = valueOf(control, totalField);
    return control.value && total && Number(control.value) > Number(total)
      ? { above_total: true }
      : null;
  };

export const maximumLength = (length: number): ValidatorFn =>
  rule('maximum_length', (value) => value.trim().length <= length);

/** Numbers are stored as +201xxxxxxxxx, but people in Egypt write and read them without the country code. */
export const localPhoneNumber = (value: string | null | undefined): string =>
  (value ?? '').replace(/^\+2(?=0)/, '');

export const isLongPassword = (value: string) => value.length >= 8;
export const hasLetterAndNumber = (value: string) => /\p{L}/u.test(value) && /[0-9]/.test(value);

export const newPassword: ValidatorFn = Validators.compose([
  notEmpty,
  rule('minimum_length', isLongPassword),
  rule('password_too_simple', hasLetterAndNumber),
])!;
