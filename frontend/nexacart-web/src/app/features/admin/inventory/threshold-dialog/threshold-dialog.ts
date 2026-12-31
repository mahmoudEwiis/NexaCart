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
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { InventoryItem } from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { notEmpty, stockThreshold } from '../../../../shared/forms/validators';

/** Sets the quantity at which a variant counts as running out. */
@Component({
  selector: 'app-threshold-dialog',
  imports: [ReactiveFormsModule, ButtonDirective, TextField],
  template: `
    <dialog #dialog aria-labelledby="threshold-heading">
      <form [formGroup]="form" (ngSubmit)="submission.submit()">
        <h1 id="threshold-heading">{{ t('inventory.threshold') }}</h1>
        @if (item(); as item) {
          <p>
            <bdi>{{ i18n.nameOf(item.product) }}</bdi> · <bdi>{{ item.sku }}</bdi>
          </p>
        }
        @if (submission.error(); as error) {
          <p class="alert" role="alert">{{ t(error) }}</p>
        }
        <app-text-field
          name="threshold"
          type="digits"
          label="field.threshold"
          hint="field.threshold.hint"
          [control]="form.controls.threshold"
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
export class ThresholdDialog {
  private readonly service = inject(InventoryService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  protected readonly item = signal<InventoryItem | null>(null);
  private saved: InventoryItem | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    threshold: ['', [notEmpty, stockThreshold]],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    this.saved = await firstValueFrom(
      this.service.setThreshold(this.item()!.variantId, Number(this.form.getRawValue().threshold)),
    );
    this.dialog().nativeElement.close();
  });

  /** Resolves to the stock with the new threshold, or to null when the user cancels. */
  open(item: InventoryItem): Promise<InventoryItem | null> {
    this.item.set(item);
    this.saved = null;
    this.submission.clear();
    this.form.reset({ threshold: String(item.lowStockThreshold) });

    const dialog = this.dialog().nativeElement;
    dialog.showModal();
    return new Promise((resolve) =>
      dialog.addEventListener('close', () => resolve(this.saved), { once: true }),
    );
  }
}
