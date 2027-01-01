import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { map, startWith, switchMap } from 'rxjs';
import { MAX_VARIANTS, ProductAttribute } from '../../../../core/catalog/product.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { SwitchField } from '../../../../shared/components/switch-field/switch-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { ChoiceGroup, VariantGroup, VariantsForm } from './variants-form';

/** The part of the product's form for prices and SKUs, and for what customers choose between. */
@Component({
  selector: 'app-product-variants',
  imports: [ButtonDirective, Message, SelectField, SwitchField, TextField],
  templateUrl: './product-variants.html',
  styleUrl: './product-variants.scss',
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
  protected readonly newChoice = inject(NonNullableFormBuilder).control('');
  private readonly choices = toSignal(
    toObservable(this.form).pipe(
      switchMap(({ choices }) =>
        choices.valueChanges.pipe(
          startWith(null),
          map(() => choices.getRawValue()),
        ),
      ),
    ),
    { initialValue: [] },
  );
  /** The attributes that customers don't choose by yet. */
  protected readonly unused = computed(() => {
    const used = this.choices().map((choice) => choice.attributeId);
    return this.attributes()
      .filter((attribute) => !used.includes(attribute.id))
      .map((attribute) => ({ value: String(attribute.id), label: this.i18n.nameOf(attribute) }));
  });

  protected addChoice(): void {
    if (this.newChoice.value) {
      this.form().addChoice(Number(this.newChoice.value));
      this.newChoice.reset();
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
