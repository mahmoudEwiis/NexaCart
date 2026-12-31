import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminPayment, Refund } from '../../../../core/orders/admin-order.models';
import { AdminOrderService } from '../../../../core/orders/admin-order.service';
import { NOTE_MAX_LENGTH } from '../../../../core/orders/order.models';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty, price } from '../../../../shared/forms/validators';

/** Asks how much of a payment goes back and why, and does it. */
@Component({
  selector: 'app-refund-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextField, TextareaField],
  template: `
    <dialog #dialog aria-labelledby="refund-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="refund-heading">{{ t('refund.do') }}</h1>
        @if (payment(); as payment) {
          <p>
            {{ t(payment.provider === 'Cash' ? 'refund.explain.cash' : 'refund.explain.online') }}
          </p>
          <p>{{ t('refund.left', { amount: i18n.formatPrice(payment.refundable) }) }}</p>
        }
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        <app-text-field
          name="amount"
          type="decimal"
          label="field.refundAmount"
          [control]="form.controls.amount"
        />
        <app-textarea-field
          name="reason"
          label="field.reason"
          hint="field.note.hint"
          [control]="form.controls.reason"
        />
        <div class="buttons">
          <button pButton type="button" severity="secondary" (click)="dialog.close()">
            {{ t('orders.back') }}
          </button>
          <button
            pButton
            type="submit"
            severity="danger"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t('refund.do') }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RefundDialog {
  private readonly orders = inject(AdminOrderService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly payment = signal<AdminPayment | null>(null);
  private returnRequestId: number | null = null;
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
    this.dialog().nativeElement.close();
  });

  /** Resolves to the refund, whatever became of it, or to null when there is none that we know of. */
  open(
    payment: AdminPayment,
    amount: number,
    returnRequestId: number | null = null,
  ): Promise<Refund | null> {
    this.payment.set(payment);
    this.returnRequestId = returnRequestId;
    this.key = crypto.randomUUID();
    this.refund = null;
    this.submission.clear();
    this.form.reset({ amount: String(amount), reason: '' });

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.refund), { once: true }),
    );
  }
}
