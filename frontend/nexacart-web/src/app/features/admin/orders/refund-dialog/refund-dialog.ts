import { ChangeDetectionStrategy, Component, inject, signal, viewChild } from '@angular/core';
import { AbstractControl, NonNullableFormBuilder } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminPayment, Refund } from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { NOTE_MAX_LENGTH } from '../../../../core/orders/order.models';
import { ToastService } from '../../../../core/toast/toast.service';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty, price } from '../../../../shared/forms/validators';

/** Asks how much of a payment goes back and why, and does it. */
@Component({
  selector: 'app-refund-dialog',
  imports: [FormDialog, TextField, TextareaField],
  templateUrl: './refund-dialog.html',
  styleUrl: './refund-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RefundDialog {
  private readonly orders = inject(AdminOrderService);
  private readonly toast = inject(ToastService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required(FormDialog);

  protected readonly payment = signal<AdminPayment | null>(null);
  private returnRequestId: string | null = null;
  /** The same for every attempt while the dialog is open, so a lost answer can't refund twice. */
  private key = '';
  private refund: Refund | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    amount: [
      '',
      [
        notEmpty,
        price,
        ({ value }: AbstractControl<string>) =>
          Number(value) > (this.payment()?.refundable ?? 0) ? { refund_too_high: true } : null,
      ],
    ],
    reason: ['', [notEmpty, maximumLength(NOTE_MAX_LENGTH)]],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    const { amount, reason } = this.form.getRawValue();
    try {
      this.refund = await firstValueFrom(
        this.orders.refund(
          this.payment()!.id,
          {
            amount: Number(amount),
            reason: reason.trim(),
            returnRequestId: this.returnRequestId,
          },
          this.key,
        ),
      );
    } catch (error) {
      throw asFieldError(error, { refund_too_high: 'amount' });
    }
    this.dialog().close();
  });

  /** Resolves to the refund, whatever became of it, or to null when there is none that we know of. */
  async open(
    payment: AdminPayment,
    amount: number,
    returnRequestId: string | null = null,
  ): Promise<Refund | null> {
    this.payment.set(payment);
    this.returnRequestId = returnRequestId;
    this.key = crypto.randomUUID();
    this.refund = null;
    this.submission.clear();
    this.form.reset({ amount: String(amount), reason: '' });

    await this.dialog().open();
    this.tell(this.refund);
    return this.refund;
  }

  /** What the payment provider answered. */
  private tell(refund: Refund | null): void {
    switch (refund?.status) {
      case 'Completed':
        return this.toast.success('refund.result.Completed');
      case 'Pending':
        return this.toast.info('refund.result.Pending');
      case 'Failed':
        return this.toast.error('refund.result.Failed');
    }
  }
}
