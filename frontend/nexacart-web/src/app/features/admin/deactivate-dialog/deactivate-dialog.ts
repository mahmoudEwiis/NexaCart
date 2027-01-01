import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder } from '@angular/forms';
import { Observable, firstValueFrom } from 'rxjs';
import { REASON_MAX_LENGTH } from '../../../core/auth/models/auth.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { FormDialog } from '../../../shared/components/form-dialog/form-dialog';
import { TextareaField } from '../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../shared/forms/validators';

/** Stops a customer or an employee from signing in, and asks why. */
@Component({
  selector: 'app-deactivate-dialog',
  imports: [FormDialog, TextareaField],
  templateUrl: './deactivate-dialog.html',
  styleUrl: './deactivate-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DeactivateDialog {
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required(FormDialog);

  /** What happens to the account. */
  readonly text = input.required<TranslationKey>();

  protected readonly fullName = signal('');
  private send: (reason: string) => Promise<void> = () => Promise.resolve();

  protected readonly form = inject(NonNullableFormBuilder).group({
    reason: ['', [notEmpty, maximumLength(REASON_MAX_LENGTH)]],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    await this.send(this.form.getRawValue().reason.trim());
    this.dialog().close();
  });

  /** Resolves to what the server answered, or to null when nothing was changed. */
  async open<T>(
    fullName: string,
    deactivate: (reason: string) => Observable<T>,
  ): Promise<T | null> {
    let changed: T | null = null;
    this.send = async (reason) => {
      changed = await firstValueFrom(deactivate(reason));
    };
    this.submission.clear();
    this.form.reset();
    this.fullName.set(fullName);

    await this.dialog().open();
    return changed;
  }
}
