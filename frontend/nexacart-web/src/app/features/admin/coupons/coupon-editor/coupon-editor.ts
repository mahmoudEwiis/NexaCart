import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { rxResource, takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { Message } from 'primeng/message';
import { firstValueFrom, forkJoin, of } from 'rxjs';
import { SessionService } from '../../../../core/auth/services/session.service';
import { CategoryAdminService } from '../../../../core/catalog/category-admin.service';
import { CatalogReference } from '../../../../core/catalog/product.models';
import { CouponAdminService } from '../../../../core/coupons/coupon-admin.service';
import {
  Coupon,
  CouponDetails,
  DISCOUNT_TYPES,
  DiscountType,
} from '../../../../core/coupons/coupon.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { ConfirmDialog } from '../../../../shared/components/confirm-dialog/confirm-dialog';
import { DateField } from '../../../../shared/components/date-field/date-field';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { SwitchField } from '../../../../shared/components/switch-field/switch-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { dayOf, lastDayBefore, startOf } from '../../../../shared/forms/days';
import { asFieldError, formSubmission } from '../../../../shared/forms/form-submission';
import { CanLeave } from '../../../../shared/forms/unsaved-changes.guard';
import {
  atMost,
  couponCode,
  discountValue,
  notBefore,
  notEmpty,
  price,
  usageLimit,
} from '../../../../shared/forms/validators';
import { CategoryPicker } from '../../catalog/category-picker/category-picker';
import { ProductPicker } from '../product-picker/product-picker';
import { PageSkeleton } from '../../../../shared/components/page-skeleton/page-skeleton';

const numberOf = (value: string): number | null => (value === '' ? null : Number(value));
const textOf = (value: number | null): string => String(value ?? '');

/** Adds a coupon, which may start as a copy, or changes one. */
@Component({
  selector: 'app-coupon-editor',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    CategoryPicker,
    ConfirmDialog,
    DateField,
    LoadError,
    Message,
    ProductPicker,
    SelectField,
    SwitchField,
    TextField,
    PageSkeleton,
  ],
  templateUrl: './coupon-editor.html',
  styleUrl: './coupon-editor.scss',
  host: { '(window:beforeunload)': 'warnBeforeClosing($event)' },
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CouponEditor implements CanLeave {
  private readonly service = inject(CouponAdminService);
  private readonly categories = inject(CategoryAdminService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  private readonly confirmation = viewChild.required(ConfirmDialog);
  /** Without it, employees only see what the coupon is limited to. */
  protected readonly canChoose = inject(SessionService).can('products.read');

  /** From the route. Missing for a new coupon. */
  readonly id = input<string>();
  private readonly couponId = computed(() => this.id() ?? null);
  /** From the query of the address: what a new coupon starts as. */
  readonly from = input<string>();

  protected readonly data = rxResource({
    params: () => ({ id: this.couponId() ?? this.from() ?? null }),
    stream: ({ params: { id } }) =>
      forkJoin({
        coupon: id === null ? of(null) : this.service.get(id),
        categories: this.canChoose ? this.categories.getAll() : of([]),
      }),
  });
  private readonly source = computed(() =>
    this.data.hasValue() ? this.data.value().coupon : null,
  );
  /** Null for a new one. */
  protected readonly coupon = computed(() => (this.couponId() === null ? null : this.source()));
  protected readonly copied = computed(() => (this.couponId() === null ? this.source() : null));

  // The names are those of the API, so its errors find their field.
  protected readonly form = inject(NonNullableFormBuilder).group({
    code: ['', [notEmpty, couponCode]],
    discountType: ['Percentage'],
    discountValue: ['', [notEmpty, discountValue('discountType')]],
    maximumDiscountAmount: ['', price],
    minimumOrderAmount: ['', price],
    /** Days, and the last one still counts. */
    startsAt: [''],
    endsAt: ['', notBefore('startsAt')],
    totalUsageLimit: ['', usageLimit],
    perCustomerUsageLimit: ['', [usageLimit, atMost('totalUsageLimit')]],
    productIds: [[] as readonly CatalogReference[]],
    categoryIds: [[] as readonly string[]],
    isActive: [true],
  });
  private readonly fields = this.form.controls;
  protected readonly type = toSignal(this.fields.discountType.valueChanges, {
    initialValue: this.fields.discountType.value,
  });
  protected readonly typeOptions = computed(() =>
    DISCOUNT_TYPES.map((type) => ({ value: type as string, label: this.t(`coupon.type.${type}`) })),
  );

  protected readonly submission = formSubmission(
    this.form,
    async () => {
      try {
        await firstValueFrom(this.service.save(this.read(), this.couponId()));
      } catch (error) {
        throw asFieldError(error, {
          coupon_code_taken: 'code',
          product_not_found: 'productIds',
          category_not_found: 'categoryIds',
        });
      }
      this.form.markAsPristine();
      await this.router.navigateByUrl('/admin/coupons');
    },
    'orders.saved',
  );

  constructor() {
    const { discountType, discountValue, maximumDiscountAmount } = this.fields;
    // Fields that are not on the page must not stop the form.
    discountType.valueChanges.pipe(takeUntilDestroyed()).subscribe((type) => {
      discountValue[type === 'FreeShipping' ? 'disable' : 'enable']();
      maximumDiscountAmount[type === 'Percentage' ? 'enable' : 'disable']();
    });
    // The rules of these fields depend on the ones before them.
    this.fields.startsAt.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.fields.endsAt.updateValueAndValidity());
    this.fields.totalUsageLimit.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.fields.perCustomerUsageLimit.updateValueAndValidity());

    effect(() => {
      const source = this.source();
      if (source) {
        this.fill(source);
      }
      if (this.copied()) {
        this.startCopy();
      }
    });
  }

  canLeave(): boolean | Promise<boolean> {
    return !this.form.dirty || this.confirmation().ask();
  }

  protected warnBeforeClosing(event: BeforeUnloadEvent): void {
    if (this.form.dirty) {
      event.preventDefault();
    }
  }

  private fill(coupon: Coupon): void {
    this.form.setValue({
      code: coupon.code,
      discountType: coupon.discountType,
      discountValue: textOf(coupon.discountValue),
      maximumDiscountAmount: textOf(coupon.maximumDiscountAmount),
      minimumOrderAmount: textOf(coupon.minimumOrderAmount),
      ...daysOf(coupon),
      totalUsageLimit: textOf(coupon.totalUsageLimit),
      perCustomerUsageLimit: textOf(coupon.perCustomerUsageLimit),
      productIds: coupon.products,
      categoryIds: coupon.categories.map(({ id }) => id),
      isActive: coupon.isActive,
    });
  }

  /** Everything stays except what only fits the old coupon. */
  private startCopy(): void {
    const { code, startsAt, endsAt, isActive } = this.fields;
    code.reset();
    isActive.setValue(true);
    if (this.copied()?.state === 'Expired') {
      startsAt.reset();
      endsAt.reset();
    }
  }

  private read(): CouponDetails {
    const values = this.form.getRawValue();
    const type = values.discountType as DiscountType;
    const coupon = this.coupon();
    // A coupon may start or end in the middle of a day. That stays, unless somebody chose another day.
    const days = coupon && daysOf(coupon);
    return {
      code: values.code.trim(),
      discountType: type,
      discountValue: type === 'FreeShipping' ? null : numberOf(values.discountValue),
      maximumDiscountAmount: type === 'Percentage' ? numberOf(values.maximumDiscountAmount) : null,
      minimumOrderAmount: numberOf(values.minimumOrderAmount),
      startsAt:
        coupon && days?.startsAt === values.startsAt
          ? coupon.startsAt
          : values.startsAt
            ? startOf(values.startsAt)
            : null,
      endsAt:
        coupon && days?.endsAt === values.endsAt
          ? coupon.endsAt
          : values.endsAt
            ? startOf(values.endsAt, 1)
            : null,
      totalUsageLimit: numberOf(values.totalUsageLimit),
      perCustomerUsageLimit: numberOf(values.perCustomerUsageLimit),
      productIds: values.productIds.map(({ id }) => id),
      categoryIds: values.categoryIds,
      isActive: values.isActive,
    };
  }
}

function daysOf({ startsAt, endsAt }: Coupon) {
  return {
    startsAt: startsAt ? dayOf(startsAt) : '',
    endsAt: endsAt ? dayOf(lastDayBefore(endsAt)) : '',
  };
}
