import { ChangeDetectionStrategy, Component, computed, inject, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { SelectButton } from 'primeng/selectbutton';
import { StoreVariant, VariantAttribute } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { choicesOf, choose } from './variant-choices';

/** Chooses a variant by its values, such as a color and a size. */
@Component({
  selector: 'app-variant-picker',
  imports: [FormsModule, SelectButton],
  templateUrl: './variant-picker.html',
  styleUrl: './variant-picker.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VariantPicker {
  protected readonly i18n = inject(I18nService);

  readonly variants = input.required<readonly StoreVariant[]>();
  readonly selected = model.required<StoreVariant>();

  protected readonly choices = computed(() =>
    choicesOf(this.variants(), this.selected()).map(({ attribute, options }) => ({
      attribute,
      // PrimeNG asks for a list that may change.
      options: [...options],
    })),
  );

  protected select({ attributeId }: VariantAttribute, value: string): void {
    this.selected.set(choose(this.variants(), this.selected(), { attributeId, value }));
  }
}
