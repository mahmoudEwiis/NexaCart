import { AbstractControl, ValidatorFn } from '@angular/forms';

/** What the user did with an image: chose a new one, removed it, or left it as it is. */
export type ImageChange = File | 'removed' | null;

/** The same limits as ImageRules.cs in the API, which also checks the content. */
export const IMAGE_TYPES: readonly string[] = ['image/jpeg', 'image/png', 'image/webp'];
const MAX_IMAGE_BYTES = 10 * 1024 * 1024;

/** Finds the usual mistakes before a slow upload. */
export const imageFile: ValidatorFn = ({ value }: AbstractControl<ImageChange>) => {
  if (!(value instanceof File)) {
    return null;
  }
  if (!IMAGE_TYPES.includes(value.type)) {
    return { image_type: true };
  }
  return value.size > MAX_IMAGE_BYTES ? { image_too_large: true } : null;
};
