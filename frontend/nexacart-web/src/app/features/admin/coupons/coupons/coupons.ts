import { ChangeDetectionStrategy, Component, computed, effect, inject, input } from '@angular/core';
import { rxResource, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ButtonDirective } from 'primeng/button';
import { TableModule } from 'primeng/table';
import { Tag } from 'primeng/tag';
import { CouponAdminService } from '../../../../core/coupons/coupon-admin.service';
import { COUPON_STATES, CouponSummary } from '../../../../core/coupons/coupon.models';
import { I18nService } from '../../../../core/i18n/services/i18n.service';
import { EmptyState } from '../../../../shared/components/empty-state/empty-state';
import { ListSkeleton } from '../../../../shared/components/list-skeleton/list-skeleton';
import { LoadError } from '../../../../shared/components/load-error/load-error';
import { SelectField } from '../../../../shared/components/select-field/select-field';
import { TextField } from '../../../../shared/components/text-field/text-field';
import { lastDayBefore } from '../../../../shared/forms/days';
import { TableFooter } from '../../table-footer/table-footer';

/** All coupons. The choices are in the address. */
@Component({
  selector: 'app-coupons',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    ButtonDirective,
    EmptyState,
    ListSkeleton,
    LoadError,
    SelectField,
    TableFooter,
    TableModule,
    Tag,
    TextField,
  ],
  templateUrl: './coupons.html',
  styleUrl: './coupons.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Coupons {
  private readonly service = inject(CouponAdminService);
  private readonly router = inject(Router);
  protected readonly i18n = inject(I18nService);
  protected readonly t = this.i18n.t;

  // From the query of the address, where people can write anything.
  readonly search = input<string>();
  readonly state = input<string>();
  readonly page = input<string>();

  private readonly filter = computed(() => ({
    search: this.search(),
    state: COUPON_STATES.find((state) => state === this.state()),
  }));
  protected readonly filtered = computed(() => Object.values(this.filter()).some(Boolean));

  protected readonly form = inject(NonNullableFormBuilder).group({ search: '', state: '' });
  protected readonly stateOptions = computed(() => [
    { value: '', label: this.t('product.anyStatus') },
    ...COUPON_STATES.map((state) => ({
      value: state as string,
      label: this.t(`coupon.state.${state}`),
    })),
  ]);

  protected readonly coupons = rxResource({
    params: () => ({
      ...this.filter(),
      page: Math.max(1, Math.trunc(Number(this.page())) || 1),
    }),
    stream: ({ params }) => this.service.find(params),
  });

  constructor() {
    effect(() => {
      const { search = '', state = '' } = this.filter();
      // Without an event, which would look like a new choice.
      this.form.setValue({ search, state }, { emitEvent: false });
    });
    this.form.controls.state.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.apply());
  }

  protected apply(): void {
    const { search, state } = this.form.getRawValue();
    // Without a page, because the old one may not exist in the new list.
    void this.router.navigate([], {
      queryParams: { search: search.trim() || null, state: state || null },
    });
  }

  /** What the coupon does, and for what. */
  protected termsOf(coupon: CouponSummary): readonly string[] {
    const { discountType, discountValue, maximumDiscountAmount, minimumOrderAmount } = coupon;
    return [
      discountType === 'FreeShipping'
        ? this.t('coupon.type.FreeShipping')
        : this.t('coupon.off', {
            amount:
              discountType === 'Percentage'
                ? `${discountValue}%`
                : this.i18n.formatPrice(discountValue ?? 0),
          }),
      maximumDiscountAmount !== null &&
        this.t('coupon.upTo', { amount: this.i18n.formatPrice(maximumDiscountAmount) }),
      minimumOrderAmount !== null &&
        this.t('coupon.fromAmount', { amount: this.i18n.formatPrice(minimumOrderAmount) }),
      coupon.isRestricted && this.t('coupon.restricted'),
    ].filter((term) => term !== false);
  }

  protected periodOf({ startsAt, endsAt }: CouponSummary): string {
    return [
      startsAt && this.t('coupon.from', { day: this.i18n.formatDay(startsAt) }),
      endsAt && this.t('coupon.until', { day: this.i18n.formatDay(lastDayBefore(endsAt)) }),
    ]
      .filter(Boolean)
      .join(' · ');
  }

  protected stateKey({ state }: CouponSummary) {
    return `coupon.state.${state}` as const;
  }

  protected severityOf({ state }: CouponSummary) {
    return state === 'Active' ? 'success' : state === 'Scheduled' ? 'info' : 'secondary';
  }

  /** PrimeNG wants an array that it could change. */
  protected rowsOf(items: readonly CouponSummary[]): CouponSummary[] {
    return items as CouponSummary[];
  }
}
