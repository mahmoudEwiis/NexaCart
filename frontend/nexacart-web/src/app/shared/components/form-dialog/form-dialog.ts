import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import { FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Dialog } from 'primeng/dialog';
import { Message } from 'primeng/message';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { FormSubmission } from '../../forms/form-submission';

/** A small form above the page. Its fields go inside. */
@Component({
  selector: 'app-form-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, Dialog, Message],
  templateUrl: './form-dialog.html',
  styleUrl: './form-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FormDialog {
  private readonly document = inject(DOCUMENT);
  protected readonly t = inject(I18nService).t;

  readonly heading = input.required<TranslationKey>();
  readonly form = input.required<FormGroup>();
  /** Closes the dialog itself once everything is saved. */
  readonly submission = input.required<FormSubmission>();
  readonly action = input<TranslationKey>('form.save');
  /** Closes it without doing anything. */
  readonly back = input<TranslationKey>('form.cancel');
  readonly severity = input<'danger'>();

  protected readonly visible = signal(false);
  private opener: HTMLElement | null = null;
  private closed: () => void = () => undefined;

  /** Resolves when it is closed, in any way. */
  open(): Promise<void> {
    this.opener = this.document.activeElement as HTMLElement | null;
    this.visible.set(true);
    return new Promise((resolve) => (this.closed = resolve));
  }

  close(): void {
    this.visible.set(false);
    // PrimeNG leaves the focus in the dialog that is gone.
    this.opener?.focus();
    this.closed();
  }
}
