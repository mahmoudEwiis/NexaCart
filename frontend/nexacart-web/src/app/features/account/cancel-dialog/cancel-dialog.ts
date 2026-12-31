import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { ApiError } from '../../../core/api/models/api-error';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { NOTE_MAX_LENGTH, Order } from '../../../core/orders/order.models';
import { OrderService } from '../../../core/orders/order.service';
import { TextareaField } from '../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { maximumLength } from '../../../shared/forms/validators';

/** Asks the customer whether, and why, to cancel an order, and does it. */
@Component({
  selector: 'app-cancel-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextareaField],
  template: `
    <dialog #dialog aria-labelledby="cancel-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="cancel-heading">{{ t('order.cancel.ask') }}</h1>
        <p>{{ t('order.cancel.text') }}</p>
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        <app-textarea-field
          name="reason"
          label="field.reason.optional"
          hint="order.cancel.hint"
          [required]="false"
          [control]="form.controls.reason"
        />
        <div class="buttons">
          <button pButton type="button" severity="secondary" autofocus (click)="dialog.close()">
            {{ t('order.cancel.keep') }}
          </button>
          <button
            pButton
            type="submit"
            severity="danger"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t('order.cancel') }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CancelDialog {
  private readonly orders = inject(OrderService);
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  readonly orderId = input.required<number>();
  private cancelled: Order | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    reason: ['', maximumLength(NOTE_MAX_LENGTH)],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const reason = this.form.getRawValue().reason.trim() || null;
    try {
      this.cancelled = await firstValueFrom(this.orders.cancel(this.orderId(), reason));
    } catch (error) {
      // The general text is for employees, who choose from many statuses.
      throw error instanceof ApiError && error.code === 'order_status_not_allowed'
        ? new ApiError(error.status, 'order_not_cancellable')
        : error;
    }
    this.dialog().nativeElement.close();
  });

  /** Resolves to the cancelled order, or to null when nothing was changed. */
  open(): Promise<Order | null> {
    this.cancelled = null;
    this.submission.clear();
    this.form.reset();

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.cancelled), { once: true }),
    );
  }
}
