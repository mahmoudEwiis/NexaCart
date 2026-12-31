import { ElementRef, Signal, inject, signal } from '@angular/core';
import { FormGroup } from '@angular/forms';
import { ApiError, errorKey } from '../../core/api/models/api-error';
import { TranslationKey } from '../../core/i18n/models/translation.models';

export interface FormSubmission {
  readonly busy: Signal<boolean>;
  /** Why the last attempt failed, unless a field explains it. */
  readonly error: Signal<TranslationKey | null>;
  submit(): Promise<void>;
}

/**
 * Sends a form once at a time, and shows the fields that the server rejected. Call it while the component is created.
 */
export function formSubmission(form: FormGroup, send: () => Promise<void>): FormSubmission {
  const host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  const busy = signal(false);
  const error = signal<TranslationKey | null>(null);

  // Moving the focus there makes screen readers say what is wrong.
  const focusFirstInvalid = () => {
    const name = Object.keys(form.controls).find((key) => form.controls[key].invalid);
    host.querySelector<HTMLElement>(`:is(input, select, textarea)[name="${name}"]`)?.focus();
  };

  const submit = async () => {
    if (busy()) {
      return;
    }

    error.set(null);
    form.markAllAsTouched();
    if (form.invalid) {
      focusFirstInvalid();
      return;
    }

    busy.set(true);
    try {
      await send();
    } catch (failure) {
      const fields = failure instanceof ApiError ? failure.fields : [];
      const known = fields.filter(({ field }) => field in form.controls);
      for (const { field, code } of known) {
        // Typing in the field runs its validators again, which removes this.
        form.controls[field].setErrors({ [code]: true });
      }

      if (known.length > 0 && known.length === fields.length) {
        focusFirstInvalid();
      } else {
        error.set(errorKey(failure));
      }
    } finally {
      busy.set(false);
    }
  };

  return { busy: busy.asReadonly(), error: error.asReadonly(), submit };
}
