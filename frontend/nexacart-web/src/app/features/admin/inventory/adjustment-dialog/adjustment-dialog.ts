import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ValidatorFn } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  ADJUSTMENT_TYPES,
  AdjustmentType,
  InventoryItem,
  REASON_MAX_LENGTH,
} from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import { maximumLength, notEmpty, stockQuantity } from '../../../../shared/forms/validators';

/** New stock explains itself. Every other change needs a reason. */
const reasonNeeded: ValidatorFn = (control: AbstractControl<string>) =>
  control.parent?.get('type')?.value === 'StockReceived' ? null : notEmpty(control);

/** Adds stock to a variant, or takes some away. */
@Component({
  selector: 'app-adjustment-dialog',
  imports: [FormDialog, SelectField, TextField],
  templateUrl: './adjustment-dialog.html',
  styleUrl: './adjustment-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdjustmentDialog {
  private readonly service = inject(InventoryService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required(FormDialog);

  protected readonly item = signal<InventoryItem | null>(null);
  private saved: InventoryItem | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    type: 'StockReceived' as string,
    quantity: ['', [notEmpty, stockQuantity]],
    reason: ['', [reasonNeeded, maximumLength(REASON_MAX_LENGTH)]],
  });
  private readonly type = toSignal(this.form.controls.type.valueChanges, {
    initialValue: this.form.controls.type.value,
  });
  protected readonly receiving = computed(() => this.type() === 'StockReceived');
  protected readonly types = computed(() =>
    ADJUSTMENT_TYPES.map((type) => ({
      value: type as string,
      label: this.t(`inventory.type.${type}`),
    })),
  );

  protected readonly submission = formSubmission(this.form, async () => {
    const { type, quantity, reason } = this.form.getRawValue();
    try {
      this.saved = await firstValueFrom(
        this.service.adjust({
          variantId: this.item()!.variantId,
          type: type as AdjustmentType,
          quantity: Number(quantity),
          reason: reason.trim() || null,
        }),
      );
    } catch (error) {
      throw asFieldError(error, { insufficient_stock: 'quantity' });
    }
    this.dialog().close();
  });

  constructor() {
    this.form.controls.type.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.form.controls.reason.updateValueAndValidity();
      // The server refused the quantity for the other type.
      this.form.controls.quantity.updateValueAndValidity();
    });
  }

  /** Resolves to the new stock, or to null when the user cancels. */
  async open(item: InventoryItem): Promise<InventoryItem | null> {
    this.item.set(item);
    this.saved = null;
    this.submission.clear();
    this.form.reset();

    await this.dialog().open();
    return this.saved;
  }
}
