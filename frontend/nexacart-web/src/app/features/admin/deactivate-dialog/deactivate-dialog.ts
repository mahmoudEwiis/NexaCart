import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Observable, firstValueFrom } from 'rxjs';
import { REASON_MAX_LENGTH } from '../../../core/auth/models/auth.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { TextareaField } from '../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../shared/forms/validators';

/** Stops a customer or an employee from signing in, and asks why. */
@Component({
  selector: 'app-deactivate-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextareaField],
  template: `
    <dialog #dialog aria-labelledby="deactivate-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="deactivate-heading">{{ t('customers.deactivate') }}</h1>
        <p>
          <bdi>{{ fullName() }}</bdi>
        </p>
        <p>{{ t(text()) }}</p>
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        <app-textarea-field
          name="reason"
          label="field.reason"
          hint="customers.reason.hint"
          [control]="form.controls.reason"
        />
        <div class="buttons">
          <button pButton type="button" severity="secondary" (click)="dialog.close()">
            {{ t('form.cancel') }}
          </button>
          <button
            pButton
            type="submit"
            severity="danger"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t('customers.deactivate') }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DeactivateDialog {
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  /** What happens to the account. */
  readonly text = input.required<TranslationKey>();

  protected readonly fullName = signal('');
  private send: (reason: string) => Promise<void> = () => Promise.resolve();

  protected readonly form = inject(NonNullableFormBuilder).group({
    reason: ['', [notEmpty, maximumLength(REASON_MAX_LENGTH)]],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    await this.send(this.form.getRawValue().reason.trim());
    this.dialog().nativeElement.close();
  });

  /** Resolves to what the server answered, or to null when nothing was changed. */
  open<T>(fullName: string, deactivate: (reason: string) => Observable<T>): Promise<T | null> {
    let changed: T | null = null;
    this.send = async (reason) => {
      changed = await firstValueFrom(deactivate(reason));
    };
    this.submission.clear();
    this.form.reset();
    this.fullName.set(fullName);

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(changed), { once: true }),
    );
  }
}
