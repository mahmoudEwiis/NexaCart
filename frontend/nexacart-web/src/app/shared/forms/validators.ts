import { AbstractControl, ValidatorFn, Validators } from '@angular/forms';

/**
 * The same rules as UserRules.cs and CatalogRules.cs in the API, with the same codes, so a field shows one text whether the browser or the
 * server rejected it. Every rule except notEmpty accepts an empty value.
 */
const rule =
  (code: string, isValid: (value: string) => boolean): ValidatorFn =>
  (control: AbstractControl<string>) =>
    control.value === '' || isValid(control.value) ? null : { [code]: true };

export const notEmpty: ValidatorFn = (control: AbstractControl<string>) =>
  control.value.trim() === '' ? { not_empty: true } : null;

export const email = rule('email', (value) => /^[^\s@]+@[^\s@]+$/.test(value.trim()));

export const phoneNumber = rule('phone_number', (value) => /^(\+20|0)1[0125]\d{8}$/.test(value));

export const slug = rule('slug', (value) => /^[a-z0-9]+(-[a-z0-9]+)*$/.test(value));

export const displayOrder = rule('inclusive_between', (value) => /^\d{1,4}$/.test(value));

/** Numbers are stored as +201xxxxxxxxx, but people in Egypt write and read them without the country code. */
export const localPhoneNumber = (value: string | null | undefined): string =>
  (value ?? '').replace(/^\+2(?=0)/, '');

export const newPassword: ValidatorFn = Validators.compose([
  notEmpty,
  rule('minimum_length', (value) => value.length >= 8),
  rule('password_too_simple', (value) => /\p{L}/u.test(value) && /[0-9]/.test(value)),
])!;
