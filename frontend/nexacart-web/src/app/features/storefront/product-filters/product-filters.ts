import {
  ChangeDetectionStrategy,
  Component,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Accordion, AccordionContent, AccordionHeader, AccordionPanel } from 'primeng/accordion';
import { ButtonDirective } from 'primeng/button';
import { Checkbox } from 'primeng/checkbox';
import { RadioButton } from 'primeng/radiobutton';
import { Slider } from 'primeng/slider';
import { ProductFilters, RATING_CHOICES, StoreBrand } from '../../../core/catalog/store.models';
import { TranslationKey } from '../../../core/i18n/models/translation.models';
import { I18nService } from '../../../core/i18n/services/i18n.service';
import { CheckboxField } from '../../../shared/components/checkbox-field/checkbox-field';
import { TextField } from '../../../shared/components/text-field/text-field';
import { formSubmission } from '../../../shared/forms/form-submission';
import { amount } from '../../../shared/forms/validators';

/** The end of the slider means any price from here on. Higher ones can be typed. */
const HIGHEST = 5000;

/** The choices of a customer, applied together with a button. */
@Component({
  selector: 'app-product-filters',
  imports: [
    ReactiveFormsModule,
    Accordion,
    AccordionContent,
    AccordionHeader,
    AccordionPanel,
    ButtonDirective,
    Checkbox,
    CheckboxField,
    RadioButton,
    Slider,
    TextField,
  ],
  templateUrl: './product-filters.html',
  styleUrl: './product-filters.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductFiltersForm {
  private readonly injector = inject(Injector);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  readonly filters = input.required<ProductFilters>();
  readonly brands = input.required<readonly StoreBrand[]>();
  readonly applied = output<ProductFilters>();

  protected readonly form = inject(NonNullableFormBuilder).group({
    minPrice: ['', amount],
    maxPrice: ['', amount],
    brandIds: [[] as readonly string[]],
    /** Zero for any. */
    minRating: 0,
    onSale: false,
    inStock: false,
  });
  protected readonly ratingChoices = [0, ...RATING_CHOICES];
  protected readonly submission = formSubmission(this.form, async () => this.apply());

  /** The parts that are open. */
  protected readonly open = signal<string[]>(['price', 'brands', 'rating']);

  /** Another way to fill in the two prices, not a part of the form. */
  protected readonly slider = new FormControl([0, HIGHEST], { nonNullable: true });
  protected readonly highest = HIGHEST;
  private readonly range = toSignal(this.slider.valueChanges, {
    initialValue: this.slider.value,
  });
  /** PrimeNG has one name for both handles, and doesn't tell screen readers where they are. */
  protected readonly handles = computed(() => {
    const [min, max] = this.range();
    return {
      startHandler: this.describe('list.minPrice', min),
      endHandler: this.describe('list.maxPrice', max),
    };
  });

  constructor() {
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.moveSlider());
    effect(() => {
      const { minPrice, maxPrice, minRating, ...others } = this.filters();
      this.form.reset({
        ...others,
        minPrice: String(minPrice ?? ''),
        maxPrice: String(maxPrice ?? ''),
        minRating: minRating ?? 0,
      });
    });
  }

  /** Not told to the slider, which would lose the handle that is being dragged. */
  protected fillPrices([min, max]: number[]): void {
    this.form.patchValue(
      {
        minPrice: min > 0 ? String(min) : '',
        maxPrice: max < HIGHEST ? String(max) : '',
      },
      { emitEvent: false },
    );
  }

  protected submit(): void {
    const { minPrice, maxPrice } = this.form.controls;
    if ((minPrice.invalid || maxPrice.invalid) && !this.open().includes('price')) {
      this.open.update((parts) => [...parts, 'price']);
      // The field that is wrong can only get the focus once it is visible.
      afterNextRender(() => void this.submission.submit(), { injector: this.injector });
    } else {
      void this.submission.submit();
    }
  }

  private describe(name: TranslationKey, price: number): Record<string, string | number> {
    return {
      'aria-label': `${this.t('list.price')}: ${this.t(name)}`,
      'aria-valuenow': price,
      'aria-valuetext': this.i18n.formatPrice(price),
    };
  }

  private moveSlider(): void {
    const { minPrice, maxPrice } = this.form.controls;
    const place = ({ value, valid }: FormControl<string>, otherwise: number) =>
      value && valid ? Math.min(Number(value), HIGHEST) : otherwise;
    const [min, max] = [place(minPrice, 0), place(maxPrice, HIGHEST)];
    this.slider.setValue([Math.min(min, max), Math.max(min, max)]);
  }

  private apply(): void {
    const { minPrice, maxPrice, minRating, ...others } = this.form.getRawValue();
    this.applied.emit({
      ...others,
      minPrice: minPrice === '' ? null : Number(minPrice),
      maxPrice: maxPrice === '' ? null : Number(maxPrice),
      minRating: minRating || null,
    });
  }
}
