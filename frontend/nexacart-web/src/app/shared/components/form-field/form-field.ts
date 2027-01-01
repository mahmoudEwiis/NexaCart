import { LiveAnnouncer } from '@angular/cdk/a11y';
import { DestroyRef, Directive, computed, effect, inject, input, signal } from '@angular/core';
import { FormControl } from '@angular/forms';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import en from '../../../core/i18n/translations/en.json';

/** In milliseconds. Screen readers first say which field has the focus now. */
const ANNOUNCEMENT_DELAY = 500;

/** What every labelled field does: it explains what is wrong once the user has left it. */
@Directive()
export abstract class FormField<T = string> {
  private readonly announcer = inject(LiveAnnouncer);
  protected readonly t = inject(I18nService).t;

  readonly control = input.required<FormControl<T>>();
  readonly label = input.required<TranslationKey>();
  /** Shown in place of the label, for fields named after something in the data. */
  readonly labelText = input<string>();
  protected readonly caption = computed(() => this.labelText() ?? this.t(this.label()));
  /** Also the id, so it must be unique on the page. */
  readonly name = input.required<string>();
  /** What browsers fill in. Set it whenever the field is about the user. */
  readonly autocomplete = input('off');
  readonly hint = input<TranslationKey>();
  readonly required = input(true);
  /** For filters in a row, whose choices explain themselves. Screen readers still need the label. */
  readonly labelHidden = input(false);

  protected readonly error = signal<TranslationKey | null>(null);
  protected readonly describedBy = computed(() => {
    const ids = [
      this.hint() ? `${this.name()}-hint` : null,
      this.error() ? `${this.name()}-error` : null,
    ].filter((id) => id !== null);
    return ids.length > 0 ? ids.join(' ') : null;
  });

  private announcement?: ReturnType<typeof setTimeout>;

  constructor() {
    // Nobody should hear about a field that is gone.
    inject(DestroyRef).onDestroy(() => clearTimeout(this.announcement));

    // Form controls aren't signals, so their changes have to be followed.
    effect((onCleanup) => {
      const control = this.control();
      const update = () => this.error.set(control.touched ? messageOf(control) : null);
      update();
      const subscription = control.events.subscribe(update);
      onCleanup(() => subscription.unsubscribe());
    });
  }

  protected announceError(): void {
    clearTimeout(this.announcement);
    const error = this.error();
    if (error) {
      this.announcement = setTimeout(
        () => void this.announcer.announce(`${this.caption()}: ${this.t(error)}`),
        ANNOUNCEMENT_DELAY,
      );
    }
  }
}

function messageOf(control: FormControl<unknown>): TranslationKey | null {
  const code = Object.keys(control.errors ?? {})[0];
  if (!code) {
    return null;
  }
  // Some errors of a whole request belong to a field.
  const key = [`validation.${code}`, `error.${code}`].find((candidate) => candidate in en);
  return (key as TranslationKey | undefined) ?? 'validation.invalid';
}
