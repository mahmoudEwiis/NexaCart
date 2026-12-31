import { LiveAnnouncer } from '@angular/cdk/a11y';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import en from '../../../core/i18n/translations/en.json';

/** In milliseconds. Screen readers first say which field has the focus now. */
const ANNOUNCEMENT_DELAY = 500;

/** A labelled text input that explains what is wrong once the user has left it. */
@Component({
  selector: 'app-text-field',
  imports: [ReactiveFormsModule],
  templateUrl: './text-field.html',
  styleUrl: './text-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TextField {
  private readonly announcer = inject(LiveAnnouncer);
  protected readonly t = inject(I18nService).t;

  readonly control = input.required<FormControl<string>>();
  readonly label = input.required<TranslationKey>();
  /** Also the id, so it must be unique on the page. Browsers use it to fill the field in. */
  readonly name = input.required<string>();
  readonly type = input<'text' | 'email' | 'tel' | 'password'>('text');
  readonly autocomplete = input.required<string>();
  readonly hint = input<TranslationKey>();
  readonly required = input(true);

  protected readonly revealed = signal(false);
  protected readonly inputType = computed(() => (this.revealed() ? 'text' : this.type()));
  /** Emails, phone numbers and passwords are written from left to right in every language. */
  protected readonly direction = computed(() => (this.type() === 'text' ? 'auto' : 'ltr'));

  protected readonly error = signal<TranslationKey | null>(null);
  protected readonly describedBy = computed(() => {
    const ids = [
      this.hint() ? `${this.name()}-hint` : null,
      this.error() ? `${this.name()}-error` : null,
    ].filter((id) => id !== null);
    return ids.length > 0 ? ids.join(' ') : null;
  });

  constructor() {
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
    const error = this.error();
    if (error) {
      setTimeout(
        () => void this.announcer.announce(`${this.t(this.label())}: ${this.t(error)}`),
        ANNOUNCEMENT_DELAY,
      );
    }
  }
}

function messageOf(control: FormControl<string>): TranslationKey | null {
  const code = Object.keys(control.errors ?? {})[0];
  if (!code) {
    return null;
  }
  const key = `validation.${code}`;
  return key in en ? (key as TranslationKey) : 'validation.invalid';
}
