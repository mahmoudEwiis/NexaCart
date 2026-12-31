import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import {
  Customer,
  CustomerSummary,
  REASON_MAX_LENGTH,
} from '../../../../core/customers/customer.models';
import { CustomerService } from '../../../../core/customers/customer.service';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../../shared/forms/validators';

/** Stops a customer from signing in, and asks why. */
@Component({
  selector: 'app-deactivate-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextareaField],
  template: `
    <dialog #dialog aria-labelledby="deactivate-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="deactivate-heading">{{ t('customers.deactivate') }}</h1>
        <p>
          <bdi>{{ customer()?.fullName }}</bdi>
        </p>
        <p>{{ t('customers.deactivate.text') }}</p>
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
          <button pButton type="submit" severity="danger" [loading]="submission.busy()">
            {{ t('customers.deactivate') }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DeactivateDialog {
  private readonly service = inject(CustomerService);
  protected readonly t = inject(I18nService).t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly customer = signal<CustomerSummary | null>(null);
  private changed: Customer | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    reason: ['', [notEmpty, maximumLength(REASON_MAX_LENGTH)]],
  });
  protected readonly submission = formSubmission(this.form, async () => {
    const reason = this.form.getRawValue().reason.trim();
    this.changed = await firstValueFrom(this.service.deactivate(this.customer()!.id, reason));
    this.dialog().nativeElement.close();
  });

  /** Resolves to null when nothing was changed. */
  open(customer: CustomerSummary): Promise<Customer | null> {
    this.changed = null;
    this.submission.clear();
    this.form.reset();
    this.customer.set(customer);

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.changed), { once: true }),
    );
  }
}
