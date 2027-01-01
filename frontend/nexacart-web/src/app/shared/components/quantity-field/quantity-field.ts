import { ChangeDetectionStrategy, Component, inject, input, model } from '@angular/core';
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
}
