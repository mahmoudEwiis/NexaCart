import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidatorFn,
} from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import {
  ADJUSTMENT_TYPES,
  AdjustmentType,
  InventoryItem,
  REASON_MAX_LENGTH,
} from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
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
  imports: [ReactiveFormsModule, ButtonDirective, SelectField, TextField],
  template: `
    <dialog #dialog aria-labelledby="adjustment-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="adjustment-heading">{{ t('inventory.adjust') }}</h1>
        @if (item(); as item) {
          <p>
            <bdi>{{ i18n.nameOf(item.product) }}</bdi> · <bdi>{{ item.sku }}</bdi>
          </p>
          <p>
            {{ t('inventory.onHand') }}: {{ item.onHand }} · {{ t('inventory.reserved') }}:
            {{ item.reserved }}
          </p>
        }
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        <app-select-field
          name="type"
          label="inventory.change"
          [options]="types()"
          [control]="form.controls.type"
        />
        <app-text-field
          name="quantity"
          type="digits"
          label="field.quantity"
          [control]="form.controls.quantity"
        />
        <app-text-field
          name="reason"
          [label]="receiving() ? 'field.reason.optional' : 'field.reason'"
          hint="field.reason.hint"
          [required]="!receiving()"
          [control]="form.controls.reason"
        />
        <div class="buttons">
          <button pButton type="button" severity="secondary" (click)="dialog.close()">
            {{ t('form.cancel') }}
          </button>
          <button
            pButton
            type="submit"
            loadingIcon="pi pi-spin pi-spinner"
            [loading]="submission.busy()"
          >
            {{ t('form.save') }}
          </button>
        </div>
      </form>
    </dialog>
  `,
  styleUrl: '../../../../shared/components/confirm-dialog/confirm-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdjustmentDialog {
  private readonly service = inject(InventoryService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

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
    this.dialog().nativeElement.close();
  });

  constructor() {
    this.form.controls.type.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => {
      this.form.controls.reason.updateValueAndValidity();
      // The server refused the quantity for the other type.
      this.form.controls.quantity.updateValueAndValidity();
    });
  }

  /** Resolves to the new stock, or to null when the user cancels. */
  open(item: InventoryItem): Promise<InventoryItem | null> {
    this.item.set(item);
    this.saved = null;
    this.submission.clear();
    this.form.reset();

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.saved), { once: true }),
    );
  }
}
