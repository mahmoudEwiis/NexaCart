import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormControl, NonNullableFormBuilder } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { AdminReturnService } from '../../../../core/orders/admin-return.service';
import {
  ANSWER_MAX_LENGTH,
  AdminReturn,
  ReturnItem,
  ReturnStatus,
} from '../../../../core/orders/return.models';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { QuantityField } from '../../../../shared/components/quantity-field/quantity-field';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty } from '../../../../shared/forms/validators';

export type ReturnAction = 'approve' | 'reject' | 'receive';

/** What can be done with a return. The usual next step comes first. */
export const RETURN_ACTIONS: Readonly<Record<ReturnStatus, readonly ReturnAction[]>> = {
  Requested: ['approve', 'reject'],
  Approved: ['receive', 'reject'],
  Received: [],
  Rejected: [],
  Cancelled: [],
};

export const RETURN_ACTION_ICONS: Readonly<Record<ReturnAction, string>> = {
  approve: 'pi-check',
  reject: 'pi-times',
  receive: 'pi-box',
};

/** Asks what an action needs to know, and does it. */
@Component({
  selector: 'app-return-dialog',
  imports: [FormDialog, QuantityField, TextareaField],
  templateUrl: './return-dialog.html',
  styleUrl: './return-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReturnDialog {
  private readonly service = inject(AdminReturnService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required(FormDialog);

  protected readonly details = signal<AdminReturn | null>(null);
  protected readonly action = signal<ReturnAction>('approve');
  private saved: AdminReturn | null = null;

  protected readonly heading = computed(() => `returns.do.${this.action()}` as const);
  protected readonly explanation = computed(() => `returns.explain.${this.action()}` as const);

  private readonly fb = inject(NonNullableFormBuilder);
  /** By the id of the item. */
  private readonly restock = this.fb.record<number>({});
  protected readonly form = this.fb.group({
    answer: [''],
    restock: this.restock,
  });

  protected readonly submission = formSubmission(this.form, async () => {
    this.saved = await firstValueFrom(this.send(this.details()!));
    this.dialog().close();
  });

  /** Resolves to the changed return, or to null when nothing was changed. */
  async open(action: ReturnAction, details: AdminReturn): Promise<AdminReturn | null> {
    this.saved = null;
    this.submission.clear();

    const { answer } = this.form.controls;
    const restock = this.restock;
    answer.setValidators([
      ...(action === 'reject' ? [notEmpty] : []),
      maximumLength(ANSWER_MAX_LENGTH),
    ]);
    answer.reset();
    for (const id of Object.keys(restock.controls)) {
      restock.removeControl(id);
    }
    for (const { id, quantity } of details.return.items) {
      // What came back damaged is rarely good enough.
      const usable = details.return.reason === 'Damaged' ? 0 : quantity;
      restock.addControl(id, this.fb.control(usable));
    }
    this.action.set(action);
    this.details.set(details);

    await this.dialog().open();
    return this.saved;
  }

  protected controlOf(item: ReturnItem): FormControl<number> | null {
    return this.restock.controls[item.id] ?? null;
  }

  private send({ return: { id }, version }: AdminReturn) {
    const { answer, restock } = this.form.getRawValue();
    switch (this.action()) {
      case 'approve':
        return this.service.approve(id, version, answer.trim() || null);
      case 'reject':
        return this.service.reject(id, version, answer.trim());
      case 'receive':
        return this.service.receive(
          id,
          version,
          Object.entries(restock).map(([item, quantity]) => ({ id: item, quantity })),
        );
    }
  }
}
