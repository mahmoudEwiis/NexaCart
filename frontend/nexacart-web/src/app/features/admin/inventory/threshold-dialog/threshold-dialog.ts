import { ChangeDetectionStrategy, Component, inject, signal, viewChild } from '@angular/core';
import { NonNullableFormBuilder } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { InventoryItem } from '../../../../core/inventory/inventory.models';
import { InventoryService } from '../../../../core/inventory/inventory.service';
import { FormDialog } from '../../../../shared/components/form-dialog/form-dialog';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../../shared/forms/form-submission';
import { notEmpty, stockThreshold } from '../../../../shared/forms/validators';

/** Sets the quantity at which a variant counts as running out. */
@Component({
  selector: 'app-threshold-dialog',
  imports: [FormDialog, TextField],
  templateUrl: './threshold-dialog.html',
  styleUrl: './threshold-dialog.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ThresholdDialog {
  private readonly service = inject(InventoryService);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  private readonly dialog = viewChild.required(FormDialog);

  protected readonly item = signal<InventoryItem | null>(null);
  private saved: InventoryItem | null = null;

  protected readonly form = inject(NonNullableFormBuilder).group({
    threshold: ['', [notEmpty, stockThreshold]],
  });

  protected readonly submission = formSubmission(this.form, async () => {
    this.saved = await firstValueFrom(
      this.service.setThreshold(this.item()!.variantId, Number(this.form.getRawValue().threshold)),
    );
    this.dialog().close();
  });

  /** Resolves to the stock with the new threshold, or to null when the user cancels. */
  async open(item: InventoryItem): Promise<InventoryItem | null> {
    this.item.set(item);
    this.saved = null;
    this.submission.clear();
    this.form.reset({ threshold: String(item.lowStockThreshold) });

    await this.dialog().open();
    return this.saved;
  }
}
