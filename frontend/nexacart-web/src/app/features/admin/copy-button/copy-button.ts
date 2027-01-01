import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  input,
  signal,
} from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { ToastService } from '../../../core/toast/toast.service';

/** In milliseconds. */
const DONE = 2000;

/** Copies a short text, such as a code. */
@Component({
  selector: 'app-copy-button',
  imports: [ButtonDirective],
  templateUrl: './copy-button.html',
  styleUrl: './copy-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CopyButton {
  private readonly toast = inject(ToastService);
  protected readonly t = inject(I18nService).t;

  readonly text = input.required<string>();

  protected readonly done = signal(false);
  private timer?: ReturnType<typeof setTimeout>;

  constructor() {
    inject(DestroyRef).onDestroy(() => clearTimeout(this.timer));
  }

  protected async copy(): Promise<void> {
    const text = this.text();
    clearTimeout(this.timer);
    try {
      // Missing without https, and browsers may refuse it.
      await navigator.clipboard.writeText(text);
    } catch {
      this.done.set(false);
      this.toast.error('form.copyFailed');
      return;
    }
    this.done.set(true);
    this.toast.success('form.copied', { text });
    this.timer = setTimeout(() => this.done.set(false), DONE);
  }
}
