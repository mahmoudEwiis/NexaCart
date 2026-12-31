import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ButtonDirective } from 'primeng/button';
import { ProductFilters, RATING_CHOICES, StoreBrand } from '../../../core/catalog/store.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { CheckboxField } from '../../../shared/components/checkbox-field/checkbox-field';
import { TextField } from '../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { amount } from '../../../shared/forms/validators';

/** The choices of a customer, applied together with a button. */
@Component({
  selector: 'app-product-filters',
  imports: [ReactiveFormsModule, ButtonDirective, CheckboxField, TextField],
  templateUrl: './product-filters.html',
  styleUrl: './product-filters.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductFiltersForm {
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly filters = input.required<ProductFilters>();
  readonly brands = input.required<readonly StoreBrand[]>();
  readonly applied = output<ProductFilters>();

  protected readonly brandIds = signal<readonly number[]>([]);
  protected readonly form = inject(NonNullableFormBuilder).group({
    minPrice: ['', amount],
    maxPrice: ['', amount],
    onSale: false,
    inStock: false,
    /** Zero for any. */
    minRating: 0,
  });
  protected readonly ratingChoices = [0, ...RATING_CHOICES];
  protected readonly submission = formSubmission(this.form, async () => this.apply());

  constructor() {
    effect(() => {
      const { brandIds, minPrice, maxPrice, onSale, inStock, minRating } = this.filters();
      this.brandIds.set(brandIds);
      this.form.reset({
        minPrice: String(minPrice ?? ''),
        maxPrice: String(maxPrice ?? ''),
        onSale,
        inStock,
        minRating: minRating ?? 0,
      });
    });
  }

  protected toggle(id: number): void {
    this.brandIds.update((ids) =>
      ids.includes(id) ? ids.filter((other) => other !== id) : [...ids, id],
    );
  }

  private apply(): void {
    const { minPrice, maxPrice, onSale, inStock, minRating } = this.form.getRawValue();
    this.applied.emit({
      brandIds: this.brandIds(),
      minPrice: minPrice === '' ? null : Number(minPrice),
      maxPrice: maxPrice === '' ? null : Number(maxPrice),
      onSale,
      inStock,
      minRating: minRating || null,
    });
  }
}
