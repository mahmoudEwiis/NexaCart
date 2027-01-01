import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  viewChild,
} from '@angular/core';
import { FormGroup, NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom } from 'rxjs';
import { Brand, Category } from '../../../../core/catalog/catalog.models';
import { ProductAdminService } from '../../../../core/catalog/product-admin.service';
import {
  PRODUCT_STATUSES,
  Product,
  ProductAttribute,
  ProductStatus,
  statusOf,
} from '../../../../core/catalog/product.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { TextareaField } from '../../../../shared/components/textarea-field/textarea-field';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import { notEmpty, slug } from '../../../../shared/forms/validators';
import { AttributeDialog } from '../attribute-dialog/attribute-dialog';
import { CategoryPicker } from '../category-picker/category-picker';
import { ProductVariants } from '../product-variants/product-variants';
import { VariantsForm } from '../product-variants/variants-form';

/** Everything about a product except its images. */
@Component({
  selector: 'app-product-form',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    AttributeDialog,
    CategoryPicker,
    Message,
    ProductVariants,
    SelectField,
    TextField,
    TextareaField,
  ],
  templateUrl: './product-form.html',
  styleUrl: './product-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProductForm implements OnInit {
  private readonly service = inject(ProductAdminService);
  private readonly i18n = inject(I18nService);
  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly t = this.i18n.t;

  /** Null to add a new one. */
  readonly product = input.required<Product | null>();
  readonly brands = input.required<readonly Brand[]>();
  readonly categories = input.required<readonly Category[]>();
  readonly attributes = input.required<readonly ProductAttribute[]>();
  readonly saved = output<Product>();

  private readonly attributeDialog = viewChild.required(AttributeDialog);
  /** With the ones that are added from here. */
  protected readonly allAttributes = linkedSignal(() => this.attributes());

  protected readonly brandOptions = computed(() => [
    { value: '', label: this.t('product.noBrand') },
    ...this.brands().map((brand) => ({
      value: String(brand.id),
      label: this.i18n.nameOf(brand),
    })),
  ]);
  protected readonly statusOptions = computed(() =>
    PRODUCT_STATUSES.map((status) => ({
      value: status as string,
      label: this.t(`product.status.${status}`),
    })),
  );

  protected readonly variants = new VariantsForm();
  protected readonly form = this.fb.group({
    name: ['', notEmpty],
    nameAr: [''],
    description: [''],
    descriptionAr: [''],
    brandId: [''],
    categoryIds: [[] as readonly number[]],
    choices: this.variants.choices,
    variants: this.variants.variants,
    slug: ['', slug],
    metaTitle: [''],
    metaDescription: [''],
    status: ['draft'],
  });

  private version = '';

  protected readonly submission = formSubmission(
    this.form as FormGroup,
    async () => {
      const product = this.product();
      const details = this.read();
      try {
        const saved = await firstValueFrom(
          product
            ? this.service.update(product.id, this.version, details)
            : this.service.add(details),
        );
        this.fill(saved);
        this.saved.emit(saved);
      } catch (error) {
        throw asFieldError(error, { slug_taken: 'slug' });
      }
    },
    'product.saved',
  );

  ngOnInit(): void {
    const product = this.product();
    if (product) {
      this.fill(product);
    }
  }

  hasChanges(): boolean {
    return this.form.dirty;
  }

  protected submit(): Promise<void> {
    // Sending with Enter doesn't leave the field first.
    this.variants.suggestSkus(this.form.controls.name.value);
    this.variants.checkDuplicates();
    return this.submission.submit();
  }

  protected async addAttribute(): Promise<void> {
    const attribute = await this.attributeDialog().open();
    if (attribute) {
      this.allAttributes.update((all) => [...all, attribute]);
      this.variants.addChoice(attribute.id);
    }
  }

  private fill(product: Product): void {
    this.version = product.version;
    this.variants.fill(product.variants);
    this.form.patchValue({
      name: product.name,
      nameAr: product.nameAr ?? '',
      description: product.description ?? '',
      descriptionAr: product.descriptionAr ?? '',
      brandId: String(product.brand?.id ?? ''),
      categoryIds: product.categories.map((category) => category.id),
      slug: product.slug,
      metaTitle: product.metaTitle ?? '',
      metaDescription: product.metaDescription ?? '',
      status: statusOf(product),
    });
    this.form.markAsPristine();
    this.form.markAsUntouched();
  }

  private read() {
    const { brandId, status, ...values } = this.form.getRawValue();
    const chosen = status as ProductStatus;
    return {
      name: values.name,
      nameAr: values.nameAr,
      description: values.description,
      descriptionAr: values.descriptionAr,
      categoryIds: values.categoryIds,
      slug: values.slug,
      metaTitle: values.metaTitle,
      metaDescription: values.metaDescription,
      brandId: brandId ? Number(brandId) : null,
      isActive: chosen !== 'archived',
      isPublished: chosen === 'published',
      variants: this.variants.read(),
    };
  }
}
