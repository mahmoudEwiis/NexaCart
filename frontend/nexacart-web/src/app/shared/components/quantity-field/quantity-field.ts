import { ChangeDetectionStrategy, Component, computed, inject, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { InputNumber } from 'primeng/inputnumber';
import { I18nService } from '../../../core/i18n/services/i18n.service';

/** How many to buy. Goes no higher than what can be ordered. */
@Component({
  selector: 'app-quantity-field',
  imports: [FormsModule, InputNumber],
  templateUrl: './quantity-field.html',
  styleUrl: './quantity-field.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class QuantityField {
  protected readonly i18n = inject(I18nService);

  readonly quantity = model.required<number>();
  readonly max = input.required<number>();
  /** The id of what is being bought. */
  readonly describedBy = input<string>();

  /** There may be fewer left than what is in the cart. That only changes when the customer does it. */
  protected readonly highest = computed(() => Math.max(this.max(), this.quantity()));

  protected change(quantity: number | null): void {
    this.quantity.set(Math.min(quantity ?? 1, this.max()));
  }
}
