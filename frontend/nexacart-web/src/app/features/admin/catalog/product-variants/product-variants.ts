import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { ButtonDirective } from 'primeng/button';
import { MAX_VARIANTS, ProductAttribute } from '../../../../core/catalog/product.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { CheckboxField } from '../../../../shared/components/checkbox-field/checkbox-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { ChoiceGroup, VariantGroup, VariantsForm } from './variants-form';

/** The part of the product's form for prices and SKUs, and for what customers choose between. */
@Component({
  selector: 'app-product-variants',
  imports: [ButtonDirective, CheckboxField, TextField],
  templateUrl: './product-variants.html',
  styleUrls: ['../../../../shared/styles/page.scss', './product-variants.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductVariants {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;
  protected readonly maxVariants = MAX_VARIANTS;

  readonly form = input.required<VariantsForm>();
  readonly attributes = input.required<readonly ProductAttribute[]>();
  /** For suggesting SKUs. */
  readonly productName = input.required<string>();
  /** The user needs an attribute that doesn't exist yet. */
  readonly attributeWanted = output();

  protected readonly tooMany = signal(false);
  protected readonly attributeNames = computed(
    () => new Map(this.attributes().map((item) => [item.id, this.i18n.nameOf(item)])),
  );
  protected readonly chosenAttribute = linkedSignal<string>(() => {
    this.attributes();
    return '';
  });

  // Reads the form, which isn't a signal, so it is a method.
  protected unusedAttributes(): readonly ProductAttribute[] {
    const used = this.form()
      .choices.getRawValue()
      .map((choice) => choice.attributeId);
    return this.attributes().filter((attribute) => !used.includes(attribute.id));
  }

  protected addChoice(): void {
    if (this.chosenAttribute()) {
      this.form().addChoice(Number(this.chosenAttribute()));
      this.chosenAttribute.set('');
    }
  }

  protected addValue(choice: ChoiceGroup): void {
    this.tooMany.set(!this.form().addValue(choice));
  }

  protected labelOf(variant: VariantGroup): string {
    return variant.controls.values.value
      .map((group) => {
        const { value, valueAr } = group.getRawValue();
        return this.i18n.nameOf({ name: value, nameAr: valueAr }) || '…';
      })
      .join(' / ');
  }

  /** Runs when the user leaves any field here. */
  protected check(): void {
    this.form().suggestSkus(this.productName());
    this.form().checkDuplicates();
  }
}
